using System.Text.Json;
using System.Text.Json.Serialization;
using NyangShinobi.Contracts;

namespace NyangShinobi.Application;

/// <summary>사용자 설정이 있으면 우선하며 잘못된 설정을 조용히 기본값으로 되돌리지 않는다.</summary>
public sealed class JsonSettingsStore(string defaultPath, string? userPath = null) : ISettingsStore
{
    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        RespectNullableAnnotations = true,
        RespectRequiredConstructorParameters = true
    };

    public async Task<GameSessionSettings> LoadAsync(CancellationToken cancellationToken)
    {
        var path = userPath is not null && File.Exists(userPath) ? userPath : defaultPath;
        await using var stream = File.OpenRead(path);
        var settings = await JsonSerializer.DeserializeAsync<GameSessionSettings>(stream, Options, cancellationToken)
            ?? throw new JsonException("설정 루트가 null입니다.");
        SettingsValidation.Validate(settings);
        var priorities = settings.Mission.SkillPriorities;
        if (priorities.IsEmpty) return settings;

        // Only explicitly registered skill templates from this installation are eligible.
        var manifestPath = Path.Combine(Path.GetDirectoryName(defaultPath)!, "asset_manifest.v0.1.json");
        var registered = new HashSet<(string Rank, string Id)>();
        if (File.Exists(manifestPath))
        {
            using var manifest = JsonDocument.Parse(await File.ReadAllBytesAsync(manifestPath, cancellationToken));
            foreach (var asset in manifest.RootElement.GetProperty("assets").EnumerateArray())
            {
                if (asset.GetProperty("role").GetString() == "skill" &&
                    asset.GetProperty("variant").GetString() is "card" or "icon" &&
                    asset.GetProperty("included").GetBoolean() && asset.GetProperty("matchingTemplate").GetBoolean() &&
                    asset.GetProperty("status").GetString() == "required")
                    registered.Add((asset.GetProperty("rank").GetString()!, asset.GetProperty("templateId").GetString()!));
            }
        }
        string[] Filter(string rank, string[] ids) => ids.Where(id => registered.Contains((rank, id))).Distinct().ToArray();
        var filtered = new SkillPriorities(Filter("lower", priorities.Lower), Filter("upper", priorities.Upper),
            Filter("extreme", priorities.Extreme));
        if (path == defaultPath &&
            (!filtered.Lower.SequenceEqual(priorities.Lower) || !filtered.Upper.SequenceEqual(priorities.Upper) ||
             !filtered.Extreme.SequenceEqual(priorities.Extreme)))
            throw new InvalidDataException("기본 인법 우선순위에 미등록 또는 중복 ID가 있습니다.");
        return settings with { Mission = settings.Mission with { SkillPriorities = filtered } };
    }
}
