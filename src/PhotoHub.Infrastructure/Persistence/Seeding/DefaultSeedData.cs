using PhotoHub.Domain.Users;

namespace PhotoHub.Infrastructure.Persistence.Seeding;

internal static class DefaultSeedData
{
    public static readonly IReadOnlyList<string> FilterNames =
    [
        "pure",
        "nineties",
        "aden",
        "brooklyn",
        "earlybird",
        "gingham",
        "hudson",
        "inkwell",
        "lofi",
        "perpetua",
        "reyes",
        "toaster",
        "walden",
        "xpro",
    ];

    public static readonly IReadOnlyList<string> TagNames =
    [
        "sunset",
        "beach",
        "water",
        "sky",
        "red",
        "flower",
        "nature",
        "blue",
        "night",
        "white",
        "tree",
        "green",
        "flowers",
        "portrait",
        "art",
        "light",
        "snow",
        "dog",
        "cat",
        "street",
        "landscape",
        "hires",
        "widescreen",
        "horizontal",
        "vertical",
        "space",
        "city",
    ];

    public static readonly IReadOnlyList<SeedUserDefinition> DemoUsers =
    [
        new(
            UserName: "alice_lens",
            Email: "alice.lens@photohub.example",
            RealName: "Alice Carter",
            About: "Landscape and golden-hour photographer.",
            Gender: Gender.Female),
        new(
            UserName: "ben_frames",
            Email: "ben.frames@photohub.example",
            RealName: "Ben Miller",
            About: "Minimalist urban architecture and street scenes.",
            Gender: Gender.Male),
        new(
            UserName: "clara_light",
            Email: "clara.light@photohub.example",
            RealName: "Clara Chen",
            About: "Natural light portraits and macro florals.",
            Gender: Gender.Female),
        new(
            UserName: "david_street",
            Email: "david.street@photohub.example",
            RealName: "David Rivera",
            About: "Night photography and city reflections.",
            Gender: Gender.Male),
        new(
            UserName: "elena_nature",
            Email: "elena.nature@photohub.example",
            RealName: "Elena Novak",
            About: "Mountain trails, coastlines, and wide skies.",
            Gender: Gender.Female),
    ];

    public static readonly IReadOnlyList<SeedPhotoDefinition> DemoPhotos =
    [
        new(
            OwnerUserName: "alice_lens",
            FilterName: "hudson",
            FileName: "sample-1.jpg",
            Description: "Golden-hour reflections along the coastal ridge.",
            Manufacturer: "Fujifilm",
            Model: "X-T5",
            Iso: 200,
            Exposure: 0.004,
            Aperture: 5.6,
            FocalLength: 35,
            Tags: ["sunset", "landscape", "water"]),
        new(
            OwnerUserName: "ben_frames",
            FilterName: "pure",
            FileName: "sample-2.jpg",
            Description: "Clean geometric lines in the morning light.",
            Manufacturer: "Sony",
            Model: "A7 IV",
            Iso: 400,
            Exposure: 0.00625,
            Aperture: 4.0,
            FocalLength: 50,
            Tags: ["city", "street", "light"]),
        new(
            OwnerUserName: "clara_light",
            FilterName: "inkwell",
            FileName: "sample-3.jpg",
            Description: "Quiet afternoon shadows across botanical petals.",
            Manufacturer: "Canon",
            Model: "EOS R6",
            Iso: 800,
            Exposure: 0.008,
            Aperture: 2.8,
            FocalLength: 85,
            Tags: ["flower", "art", "light"]),
        new(
            OwnerUserName: "david_street",
            FilterName: "nineties",
            FileName: "sample-4.jpg",
            Description: "Neon reflections on rain-slicked avenues after dusk.",
            Manufacturer: "Nikon",
            Model: "Z6 II",
            Iso: 1600,
            Exposure: 0.0166,
            Aperture: 2.0,
            FocalLength: 28,
            Tags: ["night", "city", "street"]),
        new(
            OwnerUserName: "elena_nature",
            FilterName: "lofi",
            FileName: "sample-5.jpg",
            Description: "High alpine pines meeting a crisp autumn sky.",
            Manufacturer: "Leica",
            Model: "Q3",
            Iso: 100,
            Exposure: 0.002,
            Aperture: 8.0,
            FocalLength: 28,
            Tags: ["nature", "tree", "sky"]),
    ];

    internal sealed record SeedUserDefinition(
        string UserName,
        string Email,
        string RealName,
        string About,
        Gender Gender);

    internal sealed record SeedPhotoDefinition(
        string OwnerUserName,
        string FilterName,
        string FileName,
        string Description,
        string Manufacturer,
        string Model,
        int Iso,
        double Exposure,
        double Aperture,
        double FocalLength,
        IReadOnlyList<string> Tags);
}
