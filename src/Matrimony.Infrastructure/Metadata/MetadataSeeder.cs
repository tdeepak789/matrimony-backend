using System.Text.Json;
using Matrimony.Domain.Metadata;
using Matrimony.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Matrimony.Infrastructure.Metadata;

/// <summary>
/// Loads the starter lists (embedded <c>Seed/metadata.seed.json</c>) into an empty database.
/// Runs only when the metadata table is empty, so admin edits are never overwritten.
/// </summary>
public static class MetadataSeeder
{
    private sealed record Coded(string Name, string Code);
    private sealed record City(string Name, string[] Towns);
    private sealed record State(string Name, string Code, City[] Cities);
    private sealed record SeedFile(
        string[] Religion, string[] MotherTongue, string[] Education, string[] OccupationType, string[] Occupation,
        string[] Diet, string[] Star, string[] Rasi, Dictionary<string, string[]> Caste, Coded[] Country, State[] IndiaStates);

    public static async Task SeedAsync(AppDbContext db, TimeProvider time, CancellationToken ct = default)
    {
        if (await db.MetadataOptions.AnyAsync(ct)) return;

        await using var stream = typeof(MetadataSeeder).Assembly.GetManifestResourceStream("Matrimony.Infrastructure.Seed.metadata.seed.json")
            ?? throw new InvalidOperationException("Embedded metadata seed file is missing.");
        var seed = await JsonSerializer.DeserializeAsync<SeedFile>(stream, new JsonSerializerOptions { PropertyNameCaseInsensitive = true }, ct)
            ?? throw new InvalidOperationException("Metadata seed file is empty.");
        var now = time.GetUtcNow();

        MetadataOption Add(MetadataCategory category, string name, int order, Guid? parentId = null, string? code = null)
        {
            var o = new MetadataOption
            {
                Id = Guid.CreateVersion7(), Category = category, Name = name, NormalizedName = name.ToUpperInvariant(),
                Code = code, ParentId = parentId, DisplayOrder = order, CreatedAt = now,
            };
            db.MetadataOptions.Add(o);
            return o;
        }

        void List(MetadataCategory category, IEnumerable<string> names)
        {
            var i = 0;
            foreach (var n in names) Add(category, n, i += 10);
        }

        List(MetadataCategory.Religion, seed.Religion);
        List(MetadataCategory.MotherTongue, seed.MotherTongue);
        List(MetadataCategory.Education, seed.Education);
        List(MetadataCategory.OccupationType, seed.OccupationType);
        List(MetadataCategory.Occupation, seed.Occupation);
        List(MetadataCategory.Diet, seed.Diet);
        List(MetadataCategory.Star, seed.Star);
        List(MetadataCategory.Rasi, seed.Rasi);

        var casteOrder = 0;
        foreach (var (caste, subs) in seed.Caste)
        {
            var c = Add(MetadataCategory.Caste, caste, casteOrder += 10);
            var subOrder = 0;
            foreach (var s in subs) Add(MetadataCategory.SubCaste, s, subOrder += 10, c.Id);
        }

        var countryOrder = 0;
        MetadataOption? india = null;
        foreach (var country in seed.Country)
        {
            var c = Add(MetadataCategory.Country, country.Name, countryOrder += 10, code: country.Code);
            if (country.Code == "IN") india = c;
        }
        if (india is null) throw new InvalidOperationException("Seed file must include India.");

        var stateOrder = 0;
        foreach (var state in seed.IndiaStates)
        {
            var s = Add(MetadataCategory.State, state.Name, stateOrder += 10, india.Id, state.Code);
            var cityOrder = 0;
            foreach (var city in state.Cities)
            {
                var c = Add(MetadataCategory.City, city.Name, cityOrder += 10, s.Id);
                var townOrder = 0;
                foreach (var town in city.Towns) Add(MetadataCategory.Town, town, townOrder += 10, c.Id);
            }
        }

        await db.SaveChangesAsync(ct);
    }
}
