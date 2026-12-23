using Seramik.Domain.Common;

namespace Seramik.Domain.Modules.Identity;

public enum ConsentType
{
    Kvkk,
    Cookie,
    Marketing,
    DistanceSales,
    PreInformation
}

public class ConsentRecord : BaseEntity
{
    public Guid UserId { get; set; }
    public ConsentType ConsentType { get; set; }
    public string ConsentVersion { get; set; } = "1.0";
    public bool IsGranted { get; set; }
    public string? IpAddress { get; set; }
    public string? UserAgent { get; set; }
}
