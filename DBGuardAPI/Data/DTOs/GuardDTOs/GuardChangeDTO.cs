using DBGuardAPI.Data.Enums;

namespace DBGuardAPI.Data.DTOs.GuardDTOs
{
    public class GuardChangeDTO
    {
        public int GuardId { get; set; }
        public GuardState PreviousState { get; set; }
        public GuardState NewState { get; set; }
        public string? Message { get; set; }
        public int? ActualCount { get; set; }
    }
}
