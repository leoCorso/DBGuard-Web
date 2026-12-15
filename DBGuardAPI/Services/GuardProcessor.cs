using System.Data;
using System.Data.Common;
using System.Reflection.Metadata.Ecma335;
using Dapper;
using DBGuardAPI.Data.DTOs.GuardDTOs;
using DBGuardAPI.Data.Enums;
using DBGuardAPI.Data.Models;
using DBGuardAPI.Data.Models.GuardNotifications;
using DBGuardAPI.Data.Models.NotificationTransactions;
using DBGuardAPI.Helpers;
using Google.Protobuf;
using Hangfire;
using Hangfire.Server;
using Microsoft.AspNetCore.Routing.Constraints;
using Microsoft.EntityFrameworkCore;
using Mysqlx.Session;

namespace DBGuardAPI.Services
{
    public interface IGuardProcessor
    {
        Task ProcessGuardAsync(int guardId, CancellationToken ct, GuardSource source);
    }
    public class GuardProcessor: IGuardProcessor
    {
        private readonly ApplicationDbContext _dbContext;
        private readonly CredentialProtector _credentialProtector;
        private readonly INotificationService _notificationService;
        private readonly IBackgroundJobClient _jobs;
        private readonly IRecurringJobManager _reccuringJobs;
        private readonly ILogger<GuardProcessor> _logger;
        private readonly IConfiguration _config;
        public GuardProcessor
            (ApplicationDbContext dbContext, 
            ILogger<GuardProcessor> logger, 
            CredentialProtector credentialProtector,
            INotificationService notificationService, 
            IBackgroundJobClient jobs,
            IRecurringJobManager reccuringJobs,
            IConfiguration config)
        {
            _dbContext = dbContext;
            _logger = logger;
            _credentialProtector = credentialProtector;
            _notificationService = notificationService;
            _jobs = jobs;
            _reccuringJobs = reccuringJobs;
            _config = config;
        }
        /// <summary>
        /// Runs the guard job to determine the guard state change. If state has changed it updates the guard, guard change transaction and enques a job for each enabled notificatio
        /// </summary>
        /// <param name="guardId"></param>
        /// <returns></returns>
        public async Task ProcessGuardAsync(int guardId, CancellationToken ct = default, GuardSource source = GuardSource.Schedule)
        {
            var guard = await _dbContext.Guards
                .AsNoTracking()
                .FirstOrDefaultAsync(g => g.Id == guardId, ct);

            if(guard is null || !guard.IsActive)
            {
                if(guard is null)
                {
                    _logger.LogWarning("Could not find guard {GuardId} while evaluating state", guardId);
                }
                _reccuringJobs.RemoveIfExists(GuardScheduler.JobId(guardId));
                return;
            }
            var guardDbConnection = await _dbContext.DatabaseConnections
                .AsNoTracking()
                .FirstOrDefaultAsync(db => db.Id == guard.DatabaseConnectionId, ct);
            if(guardDbConnection is null)
            {
                _logger.LogWarning("Could not find database connection {DatabaseConnectionId} when evaluating guard {GuardId}", guard.DatabaseConnectionId, guardId);
                return;
            }
            var guardChange = await EvaluateGuardStateAsync(guard, guardDbConnection, ct);
            var now = DateTime.UtcNow;
            if(guardChange is null)
            {
                await _dbContext.Guards.Where(g => g.Id == guardId)
                    .ExecuteUpdateAsync(S => S.SetProperty(g => g.LastRun, now), ct);
                return;
            }

            int triggeredInc = guardChange.NewState == GuardState.Triggered ? 1 : 0;
            int errorInc = guardChange.NewState == GuardState.Error ? 1 : 0;
            
            using var tx = await _dbContext.Database.BeginTransactionAsync(ct);
            // Change the state only if its still what we evaluated against
            int updated = await _dbContext.Guards
                .Where(g => g.Id == guardId && g.GuardState == guardChange.PreviousState)
                .ExecuteUpdateAsync(s => s
                    .SetProperty(g => g.GuardState, guardChange.NewState)
                    .SetProperty(g => g.LastRun, now)
                    .SetProperty(g => g.TotalTriggers, g => g.TotalTriggers + triggeredInc)
                    .SetProperty(g => g.TotalErrors, g => g.TotalTriggers + errorInc), ct);
            if(updated == 0)
            {
                await tx.RollbackAsync();
                _logger.LogInformation("Guard {GuardId} state changed by a concurrent run; skipping", guardId);
                return;
            }
            GuardChangeTransaction changeTransaction = new() // Create change transaction for guard state change
            {
                GuardId = guard.Id,
                GuardState = guardChange.NewState,
                PreviousGuardState = guardChange.PreviousState,
                TriggerQuery = guard.TriggerQuery,
                TriggerOperator = guard.TriggerOperator,
                TriggerValue = guard.TriggerValue,
                TriggeredValue = guardChange.ActualCount,
                Message = guardChange.Message,
                DatabaseConnectionId = guardDbConnection.Id,
                DatabaseConnectionEndPoint = guardDbConnection.EndPoint,
                DatabaseName = guardDbConnection.DatabaseName,
                DatabaseConnectionEngine = guardDbConnection.DatabaseEngine,
                DatabaseConnectionUsername = guardDbConnection.Username!,
                Source = source
            };
            _dbContext.GuardChangeTransactions.Add(changeTransaction);
            await _dbContext.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);

            // If change type send notification is enabled send notification
            bool sendNotification = changeTransaction.GuardState switch
            {
                GuardState.Triggered => guard.NotifyOnTrigger,
                GuardState.Clear => guard.NotifyOnClear,
                GuardState.Error => guard.NotifyOnError,
                _ => false
            };
            if (sendNotification)
            {
                var notificationIds = await _dbContext.GuardNotifications.Where(n => n.GuardId == guardId).Select(n => n.Id).ToListAsync();
                foreach(var id in notificationIds)
                {
                    _jobs.Enqueue<NotificationService>(n => n.ProcessNotification(id, guard.Id, changeTransaction.Id, CancellationToken.None));
                }
            }
        }

        /// <summary>
        /// Evaluates the guard state to determine if it has changed
        /// </summary>
        /// <param name="guard"></param> The guard to evaluate
        /// <returns></returns> Returns a GuardChangeDTO object with the previous and new guard states or null if the guard state has not changed
        private async Task<GuardChangeDTO?> EvaluateGuardStateAsync(Guard guard, DatabaseConnection guardDbConnection, CancellationToken ct)
        {
            try
            {
                string query = guard.TriggerQuery;
                string countColumn = guard.TriggerColumn;
                DatabaseEngine databaseEngine = guardDbConnection.DatabaseEngine;
                string endpoint = guardDbConnection.EndPoint;
                string database = guardDbConnection.DatabaseName;
                string? username = guardDbConnection.Username;
                string? password = guardDbConnection?.Password is not null ? _credentialProtector.Decrypt(guardDbConnection.Password!) : null;

                string connectionString = QueryHelper.BuildConnectionString(databaseEngine, endpoint, database, username, password);
                await using DbConnection connection = QueryHelper.GetDatabaseConnection(databaseEngine, connectionString);
                var command = new CommandDefinition(
                    commandText: query,
                    parameters: null,
                    commandTimeout: _config.GetValue("GuardQueryTimeoutSeconds", 30),
                    cancellationToken: ct
                    );
                connection.Open();
                var resultSet = (IDictionary<string, object>)await connection.QuerySingleAsync(command);
                if (!TriggerHelper.ColumnExistsInSet(countColumn, resultSet))
                {
                    if (guard.GuardState != GuardState.Error)
                    {
                        // Update guard state to error
                        return new GuardChangeDTO
                        {
                            GuardId = guard.Id,
                            PreviousState = guard.GuardState,
                            NewState = GuardState.Error,
                            Message = $"Count column '{countColumn}' not found in query result"
                        };
                    }
                    return null;
                }
                if (!int.TryParse(resultSet[countColumn].ToString(), out int count))
                {
                    // Update guard state to error if count column value is not an integer
                    if (guard.GuardState != GuardState.Error)
                    {
                        // Update guard state to error
                        return new GuardChangeDTO
                        {
                            GuardId = guard.Id,
                            PreviousState = guard.GuardState,
                            NewState = GuardState.Error,
                            Message = $"Count column '{countColumn}' value is not an integer"
                        };
                    }
                    return null;
                }
                if (TriggerHelper.EvaluateTriggerCondition(count, guard.TriggerValue, guard.TriggerOperator))
                {
                    if (guard.GuardState != GuardState.Triggered)
                    {
                        // Update guard state to triggered
                        return new GuardChangeDTO
                        {
                            GuardId = guard.Id,
                            PreviousState = guard.GuardState,
                            NewState = GuardState.Triggered,
                            ActualCount = count
                        };
                    }
                    return null;
                }
                else
                {
                    // Update guard state to clear if previously triggered
                    if (guard.GuardState != GuardState.Clear)
                    {
                        // Update guard state to error
                        return new GuardChangeDTO
                        {
                            GuardId = guard.Id,
                            PreviousState = guard.GuardState,
                            NewState = GuardState.Clear,
                            ActualCount = count
                        };
                    }
                    return null;
                }
            }
            catch (DbException ex)
            {
                _logger.LogError(ex, "Failed to connect to {Endpoint}", guardDbConnection.EndPoint);
                // Update guard state to error
                if (guard.GuardState != GuardState.Error)
                {
                    // Update guard state to error
                    return new GuardChangeDTO
                    {
                        GuardId = guard.Id,
                        PreviousState = guard.GuardState,
                        NewState = GuardState.Error,
                        Message = ex.Message
                    };
                }
                return null;
            }
            catch (OperationCanceledException ex)
            {
                _logger.LogError(ex, "Connection to {Endpoint} timed out", guardDbConnection.EndPoint);
                // Update guard state to error
                if (guard.GuardState != GuardState.Error)
                {
                    // Update guard state to error
                    return new GuardChangeDTO
                    {
                        GuardId = guard.Id,
                        PreviousState = guard.GuardState,
                        NewState = GuardState.Error,
                        Message = ex.Message
                    };
                }
                return null;
            }
            catch(Exception ex)
            {
                _logger.LogError(ex, "Unknown error");
                if(guard.GuardState != GuardState.Error)
                {
                    return new GuardChangeDTO
                    {
                        GuardId = guard.Id,
                        PreviousState = guard.GuardState,
                        NewState = GuardState.Error,
                        Message = ex.Message
                    };
                }
                return null;
            }
        }

    }
}
