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
using Microsoft.EntityFrameworkCore;
using Mysqlx.Session;

namespace DBGuardAPI.Services
{
    public interface IGuardProcessor
    {
        Task ProcessGuardAsync(int guardId);
    }
    public class GuardProcessor: IGuardProcessor
    {
        private readonly ApplicationDbContext _dbContext;
        private readonly CredentialProtector _credentialProtector;
        private readonly INotificationService _notificationService;
        private readonly IBackgroundJobClient _jobs;
        private readonly IRecurringJobManager _reccuringJobs;
        private readonly ILogger<GuardProcessor> _logger;
        public GuardProcessor
            (ApplicationDbContext dbContext, 
            ILogger<GuardProcessor> logger, 
            CredentialProtector credentialProtector,
            INotificationService notificationService, 
            IBackgroundJobClient jobs,
            IRecurringJobManager reccuringJobs)
        {
            _dbContext = dbContext;
            _logger = logger;
            _credentialProtector = credentialProtector;
            _notificationService = notificationService;
            _jobs = jobs;
            _reccuringJobs = reccuringJobs;
        }
        /// <summary>
        /// Runs the guard job to determine the guard state change. If state has changed it updates the guard, guard change transaction and enques a job for each enabled notificatio
        /// </summary>
        /// <param name="guardId"></param>
        /// <returns></returns>
        public async Task ProcessGuardAsync(int guardId)
        {
            var guard = await _dbContext.Guards.FindAsync(guardId);
            if(guard is null || !guard.IsActive)
            {
                _logger.LogWarning("Could not find guard {GuardId} while evaluating state", guardId);
                _reccuringJobs.RemoveIfExists(GuardScheduler.JobId(guardId));
                return;
            }
            var guardDbConnection = await _dbContext.DatabaseConnections.FindAsync(guard.DatabaseConnectionId);
            if(guardDbConnection is null)
            {
                _logger.LogWarning("Could not find database connection {DatabaseConnectionId} when evaluating guard {GuardId}", guard.DatabaseConnectionId, guardId);
                return;
            }
            using var tx = await _dbContext.Database.BeginTransactionAsync();
            var guardChange = await EvaluateGuardStateAsync(guard, guardDbConnection);
            guard.LastRun = DateTime.UtcNow;
            if(guardChange is not null) // If no change just save last run and return
            {
                guard.GuardState = guardChange.NewState;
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
                    DatabaseConnectionUsername = guardDbConnection.Username!
                };
                switch(changeTransaction.GuardState)
                {
                    case GuardState.Triggered:
                        guard.TotalTriggers++;
                        break;
                    case GuardState.Error:
                        guard.TotalErrors++;
                        break;
                }
                await _dbContext.GuardChangeTransactions.AddAsync(changeTransaction);
                await _dbContext.SaveChangesAsync();
                await tx.CommitAsync();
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
                    List<GuardNotification> notifications = await _dbContext.GuardNotifications.Where(n => n.GuardId == guardId).ToListAsync();
                    foreach(var notification in notifications)
                    {
                        _jobs.Enqueue<NotificationService>(n => n.ProcessNotification(notification.Id, guard.Id, changeTransaction.Id));
                    }
                }
            }
            else
            {
                await _dbContext.SaveChangesAsync();
                await tx.CommitAsync();
            }
        }

        /// <summary>
        /// Evaluates the guard state to determine if it has changed
        /// </summary>
        /// <param name="guard"></param> The guard to evaluate
        /// <returns></returns> Returns a GuardChangeDTO object with the previous and new guard states or null if the guard state has not changed
        private async Task<GuardChangeDTO?> EvaluateGuardStateAsync(Guard guard, DatabaseConnection guardDbConnection)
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
                using IDbConnection connection = QueryHelper.GetDatabaseConnection(databaseEngine, connectionString);
                connection.Open();
                IDictionary<string, object> resultSet = connection.QuerySingle(query);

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
                _logger.LogError(ex, "Failed to connect to {Endpoint}", guard.DatabaseConnection!.EndPoint);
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
                _logger.LogError(ex, "Connection to {Endpoint} timed out", guard.DatabaseConnection!.EndPoint);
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
