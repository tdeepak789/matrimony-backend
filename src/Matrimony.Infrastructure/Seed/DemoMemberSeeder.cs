using Matrimony.Domain.Members;
using Matrimony.Domain.Metadata;
using Matrimony.Infrastructure.Identity;
using Matrimony.Infrastructure.Persistence;
using Matrimony.Infrastructure.Profiles;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using SkiaSharp;

namespace Matrimony.Infrastructure.Seed;

public sealed class DemoDataOptions
{
    public const string SectionName = "DemoData";

    /// <summary>How many demo members to create in an empty development database. 0 turns it off.</summary>
    public int Members { get; set; }
    public string? Password { get; set; }
}

/// <summary>
/// DEVELOPMENT ONLY. Creates complete demo members (with generated placeholder photos) so search, match %
/// and interests can be tried locally. Runs once: skipped when any demo member already exists.
/// Demo accounts use the reserved <c>.test</c> domain and +91 69999 0xxxx numbers.
/// </summary>
public static class DemoMemberSeeder
{
    public const string EmailDomain = "demo.shubhvivah.test";

    private static readonly string[] Female = ["Ananya", "Bhavana", "Chandana", "Divya", "Gayathri", "Harika", "Keerthi", "Lakshmi", "Meghana", "Navya",
        "Pooja", "Ramya", "Sahithi", "Swathi", "Tejaswini", "Usha", "Vaishnavi", "Yamini", "Sravya", "Kavya"];
    private static readonly string[] Male = ["Aditya", "Bharath", "Chaitanya", "Dinesh", "Ganesh", "Harsha", "Karthik", "Mahesh", "Nikhil", "Pavan",
        "Rahul", "Sai", "Srikanth", "Tarun", "Uday", "Varun", "Vamsi", "Kiran", "Ravi", "Suresh"];
    private static readonly string[] Surnames = ["Rao", "Reddy", "Sharma", "Naidu", "Chowdary", "Gupta", "Iyer", "Menon", "Varma", "Sastry"];
    private static readonly string[] Gothrams = ["Bharadwaja", "Kashyapa", "Vasishta", "Atreya", "Kaundinya", "Srivatsa", "Harita", "Gautama"];
    private static readonly string[] FavouredCastes = ["Brahmin", "Reddy", "Kamma", "Kapu", "Brahmin", "Reddy", "Vysya", "Nair"];

    public static async Task SeedAsync(IServiceProvider sp, CancellationToken ct = default)
    {
        var o = sp.GetRequiredService<IConfiguration>().GetSection(DemoDataOptions.SectionName).Get<DemoDataOptions>();
        if (o is null || o.Members <= 0 || string.IsNullOrWhiteSpace(o.Password)) return;

        var db = sp.GetRequiredService<AppDbContext>();
        if (await db.Users.AnyAsync(u => u.Email!.EndsWith("@" + EmailDomain), ct)) return;

        var users = sp.GetRequiredService<UserManager<AppUser>>();
        var photos = sp.GetRequiredService<PhotoService>();
        var now = sp.GetRequiredService<TimeProvider>().GetUtcNow();
        var today = DateOnly.FromDateTime(now.UtcDateTime);
        var rnd = new Random(2026);

        var options = await db.MetadataOptions.AsNoTracking().Where(x => x.IsActive).ToListAsync(ct);
        List<MetadataOption> Of(MetadataCategory c, Guid? parent = null)
            => options.Where(x => x.Category == c && (parent is null || x.ParentId == parent)).ToList();
        T Pick<T>(IReadOnlyList<T> list) => list[rnd.Next(list.Count)];

        var india = options.First(x => x.Category == MetadataCategory.Country && x.Code == "IN");
        var statesWithCities = Of(MetadataCategory.State).Where(s => options.Any(c => c.ParentId == s.Id)).ToList();
        var abroad = Of(MetadataCategory.Country).Where(c => c.Code is "US" or "GB" or "AE" or "AU").ToList();
        var abroadCities = new Dictionary<string, string> { ["US"] = "Dallas", ["GB"] = "London", ["AE"] = "Dubai", ["AU"] = "Sydney" };

        for (var i = 1; i <= o.Members; i++)
        {
            var female = i % 2 == 1;
            var first = female ? Female[(i / 2) % Female.Length] : Male[(i / 2) % Male.Length];
            var last = Surnames[rnd.Next(Surnames.Length)];
            var phone = $"+91699990{i:D4}";
            var email = $"demo{i:D2}@{EmailDomain}";
            if (await db.Users.AnyAsync(u => u.UserName == email || u.NormalizedEmail == email.ToUpper() || u.PhoneNumber == phone, ct)) continue;
            var user = new AppUser
            {
                Id = Guid.CreateVersion7(), UserName = email, PhoneNumber = phone, PhoneNumberConfirmed = true,
                Email = email, EmailConfirmed = true, CreatedAt = now.AddDays(-rnd.Next(0, 60)),
            };
            var created = await users.CreateAsync(user, o.Password);
            if (!created.Succeeded)
                throw new InvalidOperationException("Demo member: " + string.Join("; ", created.Errors.Select(e => e.Description)));
            await users.AddToRoleAsync(user, Roles.Member);

            var caste = Of(MetadataCategory.Caste).FirstOrDefault(c => c.Name == FavouredCastes[rnd.Next(FavouredCastes.Length)])
                ?? Pick(Of(MetadataCategory.Caste));
            var subs = Of(MetadataCategory.SubCaste, caste.Id);
            var nativeState = Pick(statesWithCities);
            var nativeCity = Pick(Of(MetadataCategory.City, nativeState.Id));
            var worksAbroad = rnd.Next(5) == 0 && abroad.Count > 0;
            var workState = worksAbroad ? null : Pick(statesWithCities);
            var workCountry = worksAbroad ? Pick(abroad) : india;
            var occType = Pick(Of(MetadataCategory.OccupationType));

            db.MemberProfiles.Add(new MemberProfile
            {
                UserId = user.Id,
                CreatedFor = rnd.Next(3) == 0 ? ProfileCreatedFor.Parent : ProfileCreatedFor.Self,
                FirstName = first,
                LastName = last,
                Gender = female ? Gender.Female : Gender.Male,
                DateOfBirth = today.AddYears(-rnd.Next(22, 36)).AddDays(-rnd.Next(0, 365)),
                TimeOfBirth = rnd.Next(2) == 0 ? new TimeOnly(rnd.Next(0, 24), rnd.Next(0, 4) * 15) : null,
                MaritalStatus = rnd.Next(10) == 0 ? MaritalStatus.Divorced : MaritalStatus.NeverMarried,
                MotherTongueId = Pick(Of(MetadataCategory.MotherTongue).Take(4).ToList()).Id,
                HeightCm = female ? rnd.Next(150, 171) : rnd.Next(165, 186),
                CasteId = caste.Id,
                SubCasteId = subs.Count > 0 ? Pick(subs).Id : null,
                Gothram = Pick(Gothrams),
                StarId = Pick(Of(MetadataCategory.Star)).Id,
                RasiId = Pick(Of(MetadataCategory.Rasi)).Id,
                EducationId = Pick(Of(MetadataCategory.Education)).Id,
                OccupationTypeId = occType.Id,
                OccupationId = Pick(Of(MetadataCategory.Occupation)).Id,
                AnnualIncomeLakh = rnd.Next(4) == 0 ? null : rnd.Next(4, 60),
                NativeStateId = nativeState.Id,
                NativeCityId = nativeCity.Id,
                WorkCountryId = workCountry.Id,
                WorkStateId = workState?.Id,
                WorkCityId = workState is null ? null : Pick(Of(MetadataCategory.City, workState.Id)).Id,
                WorkCityText = worksAbroad ? abroadCities.GetValueOrDefault(workCountry.Code ?? "", "Abroad") : null,
                DietId = Pick(Of(MetadataCategory.Diet)).Id,
                About = $"Hi, I am {first}. I value family, honesty and a good sense of humour. (Demo profile for local testing.)",
                PhotoVisibility = ((i + 1) / 2 % 4) switch { 0 => PhotoVisibility.AcceptedOnly, 3 => PhotoVisibility.InterestSent, _ => PhotoVisibility.AllMembers },
                CreatedAt = user.CreatedAt,
                UpdatedAt = user.CreatedAt,
            });
            await db.SaveChangesAsync(ct);

            // Most demo members get one or two generated placeholder photos (initials on a coloured card).
            var photoCount = i % 5 == 0 ? 0 : i % 3 == 0 ? 2 : 1;
            for (var n = 0; n < photoCount; n++)
            {
                using var png = Placeholder($"{first[0]}{last[0]}", (i * 37 + n * 90) % 360);
                await photos.UploadAsync(user.Id, png, png.Length, ct);
            }
        }
    }

    private static MemoryStream Placeholder(string initials, float hue)
    {
        var info = new SKImageInfo(600, 800);
        using var surface = SKSurface.Create(info);
        var canvas = surface.Canvas;
        using (var bg = new SKPaint())
        {
            bg.Shader = SKShader.CreateLinearGradient(new SKPoint(0, 0), new SKPoint(600, 800),
                [SKColor.FromHsl(hue, 55, 45), SKColor.FromHsl((hue + 40) % 360, 60, 25)], SKShaderTileMode.Clamp);
            canvas.DrawRect(info.Rect, bg);
        }
        using var font = new SKFont(SKTypeface.Default, 220);
        using var text = new SKPaint { Color = SKColors.White.WithAlpha(230), IsAntialias = true };
        canvas.DrawText(initials, 300, 480, SKTextAlign.Center, font, text);
        using var image = surface.Snapshot();
        using var data = image.Encode(SKEncodedImageFormat.Png, 100);
        return new MemoryStream(data.ToArray());
    }
}
