using System.ComponentModel.DataAnnotations;
using NLDMAP.Application.Administration;

namespace NLDMAP.Application.Accounts;

public sealed class AccountDemographics
{
    [StringLength(18, ErrorMessage = "La CURP debe tener 18 caracteres.")]
    public string? Curp { get; set; }
    public string? Sex { get; set; }
    public int? BirthYear { get; set; }
    [StringLength(160)] public string? StreetAddress { get; set; }
    [StringLength(5)] public string? PostalCode { get; set; }
    [StringLength(100)] public string? Municipality { get; set; }
    [StringLength(100)] public string? State { get; set; }
    [StringLength(100)] public string? Country { get; set; }
    [StringLength(120)] public string? Occupation { get; set; }
    public string? Education { get; set; }

    public static IReadOnlyList<(string Value, string Label)> SexOptions { get; } =
    [
        ("female", "Femenino"), ("male", "Masculino"), ("intersex", "Intersexual"),
        ("prefer-not-to-say", "Prefiero no responder")
    ];

    public static IReadOnlyList<(string Value, string Label)> EducationOptions { get; } =
    [
        ("none", "Sin escolaridad"), ("primary", "Primaria"), ("secondary", "Secundaria"),
        ("high-school", "Bachillerato"), ("technical", "Técnica"), ("undergraduate", "Licenciatura"),
        ("postgraduate", "Posgrado"), ("prefer-not-to-say", "Prefiero no responder")
    ];
}

public sealed record AccountProfileDetails(AccountDemographics Demographics, bool HasPhoto);

public interface IAccountProfileStore
{
    Task<AccountProfileDetails> GetAsync(ActorSession actor, CancellationToken cancellation);
    Task SaveAsync(ActorSession actor, AccountDemographics demographics, CancellationToken cancellation);
    Task<byte[]?> GetPhotoAsync(ActorSession actor, CancellationToken cancellation);
    Task SavePhotoAsync(ActorSession actor, byte[]? jpeg, CancellationToken cancellation);
}

public interface IAccountPhotoEncoder
{
    byte[] Encode(Stream source);
}

public sealed class AccountProfileService(ICurrentActor current, IAccountProfileStore store, IAccountPhotoEncoder photos)
{
    public const int MaxPhotoBytes = 5 * 1024 * 1024;
    private static readonly System.Text.RegularExpressions.Regex CurpPattern =
        new(@"^[A-Z]{4}[0-9]{6}[HMX][A-Z]{5}[A-Z0-9][0-9]$", System.Text.RegularExpressions.RegexOptions.NonBacktracking);

    public async Task<AccountProfileDetails> GetAsync() => await store.GetAsync(await current.GetAsync(), default);

    public async Task SaveAsync(AccountDemographics input)
    {
        var values = new AccountDemographics
        {
            Curp = Clean(input.Curp)?.ToUpperInvariant(), Sex = Clean(input.Sex), BirthYear = input.BirthYear,
            StreetAddress = Clean(input.StreetAddress), PostalCode = Clean(input.PostalCode),
            Municipality = Clean(input.Municipality), State = Clean(input.State), Country = Clean(input.Country),
            Occupation = Clean(input.Occupation), Education = Clean(input.Education)
        };

        var errors = new List<ValidationResult>();
        if (!Validator.TryValidateObject(values, new ValidationContext(values), errors, validateAllProperties: true))
            throw new AdministrationException(errors[0].ErrorMessage ?? "Revisa los datos del perfil.");
        if (values.Curp is { } curp && !CurpPattern.IsMatch(curp))
            throw new AdministrationException("Revisa el formato de tu CURP.");
        if (values.BirthYear is { } year && (year < 1900 || year > DateTime.Today.Year))
            throw new AdministrationException("Escribe un año de nacimiento válido.");
        if (values.PostalCode is { } code && (code.Length != 5 || !code.All(char.IsAsciiDigit)))
            throw new AdministrationException("El código postal debe tener cinco dígitos.");
        if (values.Sex is { } sex && !AccountDemographics.SexOptions.Any(option => option.Value == sex))
            throw new AdministrationException("Selecciona una opción válida de sexo.");
        if (values.Education is { } education && !AccountDemographics.EducationOptions.Any(option => option.Value == education))
            throw new AdministrationException("Selecciona una opción válida de escolaridad.");

        await store.SaveAsync(await current.GetAsync(), values, default);
    }

    public Task<byte[]?> GetPhotoAsync(ActorSession actor, CancellationToken cancellation) =>
        store.GetPhotoAsync(actor, cancellation);

    public Task RemovePhotoAsync(ActorSession actor, CancellationToken cancellation) =>
        store.SavePhotoAsync(actor, null, cancellation);

    public Task SavePhotoAsync(ActorSession actor, Stream source, long length, CancellationToken cancellation)
    {
        if (length is <= 0 or > MaxPhotoBytes)
            throw new AdministrationException("Selecciona una foto JPG o PNG de hasta 5 MB.");

        return store.SavePhotoAsync(actor, photos.Encode(source), cancellation);
    }

    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
