using DBGuardAPI.Data.Models;
using Hangfire;
using Hangfire.Storage;
using Microsoft.EntityFrameworkCore;

namespace DBGuardAPI.Services
{
    public class GuardJobReconciler(IServiceProvider _sp): IHostedService
    {
        public async Task StartAsync(CancellationToken ct)
        {
            using var scope = _sp.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            var scheduler = scope.ServiceProvider.GetRequiredService<IGuardScheduler>();
            var jobs = scope.ServiceProvider.GetRequiredService<IRecurringJobManager>();
            var guards = await db.Guards.AsNoTracking().ToListAsync(ct);
            // Sync job cron schedules and remove if inactive
            foreach(var guard in guards)
            {
                scheduler.Sync(guard);
            }
            // Remove recurring jobs if inactive or guard doesnt exist
            var validIds = guards.Where(g => g.IsActive).Select(g => GuardScheduler.JobId(g.Id)).ToHashSet();
            using var conn = JobStorage.Current.GetConnection();
            var jobsToRemove = conn.GetRecurringJobs().Where(j => j.Id.StartsWith("guard-") && !validIds.Contains(j.Id));
            foreach(var jobToRemove in jobsToRemove)
            {
                jobs.RemoveIfExists(jobToRemove.Id);
            }
        }
        public Task StopAsync(CancellationToken ct) => Task.CompletedTask;
    }
}
