using DBGuardAPI.Data.Models;
using Hangfire;
using DBGuardAPI.Data.Enums;
namespace DBGuardAPI.Services
{
    public interface IGuardScheduler
    {
        void Sync(Guard guard);
        void Remove(int guardId);
    }
    public class GuardScheduler(IRecurringJobManager _jobs): IGuardScheduler
    {
        public static string JobId(int guardId) => $"guard-{guardId}";

        public void Sync(Guard guard)
        {
            if(guard.IsActive)
            {
                _jobs.AddOrUpdate<GuardProcessor>(JobId(guard.Id), p => p.ProcessGuardAsync(guard.Id, CancellationToken.None, GuardSource.Schedule), guard.CronSchedule.ToString());
            }
            else
            {
                _jobs.RemoveIfExists(JobId(guard.Id));
            }
        }
        public void Remove(int guardId) => _jobs.RemoveIfExists(JobId(guardId));
    }
}
