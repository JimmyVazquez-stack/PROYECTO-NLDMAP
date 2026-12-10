namespace NLDMAP.Infrastructure.Persistence;

public sealed class AccountDemographicRow
{
    public string UserId { get; set; } = "";
    public string? ProtectedCurp { get; set; }
    public string? Sex { get; set; }
    public int? BirthYear { get; set; }
    public string? ProtectedStreetAddress { get; set; }
    public string? ProtectedPostalCode { get; set; }
    public string? Municipality { get; set; }
    public string? State { get; set; }
    public string? Country { get; set; }
    public string? Occupation { get; set; }
    public string? Education { get; set; }
}

public sealed class AccountProfilePhotoRow
{
    public string UserId { get; set; } = "";
    public byte[] Jpeg { get; set; } = [];
}
