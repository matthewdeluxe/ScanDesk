using System.Text.Json;
using System.Text.Json.Serialization;
using NAPS2.Scan;

namespace ScanDesk;

/// <summary>
/// One physical scanner. WIA is the connection that gets used, and TWAIN is kept
/// as the alternate when both drivers advertise the same name.
/// </summary>
public sealed class DeviceChoice
{
    public DeviceChoice(ScanDevice primary, ScanDevice? alternate = null)
    {
        Primary = primary;
        Alternate = alternate;
    }

    public ScanDevice Primary { get; }
    public ScanDevice? Alternate { get; }
    public bool UseAlternate { get; set; }

    public ScanDevice Active => UseAlternate && Alternate != null ? Alternate : Primary;

    public string Key => ScannerPairing.KeyFor(Active);

    public string Display
    {
        get
        {
            if (Alternate == null) return $"{Primary.Name}   ({ScannerPairing.DriverLabel(Primary.Driver)})";
            return UseAlternate ? $"{Active.Name}   (TWAIN)" : Active.Name;
        }
    }

    public bool Matches(string? key) =>
        key == ScannerPairing.KeyFor(Primary) || (Alternate != null && key == ScannerPairing.KeyFor(Alternate));

    public void SelectKey(string? key) =>
        UseAlternate = Alternate != null && key == ScannerPairing.KeyFor(Alternate);

    public override string ToString() => Display;
}

/// <summary>Pairs WIA and TWAIN listings that are the same scanner.</summary>
public static class ScannerPairing
{
    public static string KeyFor(ScanDevice device) => $"{device.Driver}|{device.ID}";

    public static string DriverLabel(Driver driver) => driver == Driver.Twain ? "TWAIN" : "WIA";

    public static List<DeviceChoice> Pair(IEnumerable<ScanDevice> devices)
    {
        var list = devices.ToList();
        var used = new bool[list.Count];
        var result = new List<DeviceChoice>();
        for (int i = 0; i < list.Count; i++)
        {
            if (used[i]) continue;
            used[i] = true;
            ScanDevice? partner = null;
            for (int j = i + 1; j < list.Count; j++)
            {
                if (used[j] || list[j].Driver == list[i].Driver) continue;
                if (!string.Equals(list[i].Name, list[j].Name, StringComparison.OrdinalIgnoreCase)) continue;
                used[j] = true;
                partner = list[j];
                break;
            }

            var primary = list[i];
            var alternate = partner;
            if (alternate != null && Rank(alternate.Driver) < Rank(primary.Driver))
                (primary, alternate) = (alternate, primary);
            result.Add(new DeviceChoice(primary, alternate));
        }
        return result;
    }

    // WIA first, then TWAIN, then anything else.
    private static int Rank(Driver driver) => driver switch
    {
        Driver.Wia => 0,
        Driver.Twain => 1,
        _ => 2
    };
}

/// <summary>How aggressive "Skip blanks" is. Coverage is the non-white percentage under which a page is dropped.</summary>
public static class BlankPageLevels
{
    public static (int White, int Coverage) Thresholds(string? level) => level switch
    {
        "Gentle" => (70, 8),
        "Strict" => (80, 25),
        _ => (70, 15)
    };
}

/// <summary>The scan settings a preset sets in one click.</summary>
public sealed record ScanProfile(bool TwoSided, string ColorMode, int Dpi, string Paper, bool SkipBlank, bool Deskew, bool Ocr)
{
    [JsonIgnore]
    public string ColorLabel => ColorMode switch { "Gray" => "Grayscale", "BW" => "Black & White", _ => "Color" };

    /// <summary>Feeder or Flatbed. Older saved presets omit it and stay on the feeder.</summary>
    public string Source { get; init; } = "Feeder";

    /// <summary>Gentle, Normal, or Strict. Only used when skip-blanks is on.</summary>
    public string BlankSensitivity { get; init; } = "Normal";

    [JsonIgnore]
    public bool Flatbed => Source == "Flatbed";

    /// <summary>Full description, e.g. "Two-sided · Black &amp; White · 300 dpi · Letter · OCR".</summary>
    [JsonIgnore]
    public string Summary
    {
        get
        {
            var parts = new List<string> { Flatbed ? "Flatbed" : TwoSided ? "Two-sided" : "One-sided", ColorLabel, $"{Dpi} dpi", Paper };
            if (SkipBlank && BlankSensitivity != "Normal") parts.Add($"{BlankSensitivity} blanks");
            if (Ocr) parts.Add("OCR");
            return string.Join("  ·  ", parts);
        }
    }

    /// <summary>Short description for a preset tile, e.g. "2-sided · B&amp;W · OCR".</summary>
    [JsonIgnore]
    public string Short
    {
        get
        {
            var color = ColorMode switch { "Gray" => "Gray", "BW" => "B&W", _ => "Color" };
            var parts = new List<string> { Flatbed ? "Flatbed" : TwoSided ? "2-sided" : "1-sided", color };
            if (Dpi != 300) parts.Add($"{Dpi} dpi");
            if (Paper != "Letter") parts.Add(Paper);
            if (SkipBlank && BlankSensitivity != "Normal") parts.Add(BlankSensitivity);
            if (Ocr) parts.Add("OCR");
            return string.Join(" · ", parts);
        }
    }
}

public sealed class AppSettings
{
    public string? DeviceKey { get; set; }
    public ScanProfile? MyPreset { get; set; }
    public string Source { get; set; } = "Feeder"; // Feeder | Flatbed
    public bool TwoSided { get; set; }
    public string ColorMode { get; set; } = "Color";   // Color | Gray | BW
    public int Dpi { get; set; } = 300;
    public string Paper { get; set; } = "Letter";      // Letter | Legal
    public bool SkipBlank { get; set; } = true;
    public string BlankSensitivity { get; set; } = "Normal"; // Gentle | Normal | Strict
    public bool Deskew { get; set; } = true;
    public bool Ocr { get; set; } = true;
    public bool AutoSave { get; set; }
    public bool OpenAfterSave { get; set; }
    public string SaveFolder { get; set; } =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "Scans");

    [JsonIgnore]
    public ScanProfile CurrentProfile => new(TwoSided, ColorMode, Dpi, Paper, SkipBlank, Deskew, Ocr)
    {
        Source = Source,
        BlankSensitivity = BlankSensitivity
    };

    private static string FilePath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "ScanDesk", "settings.json");

    public static AppSettings Load()
    {
        try
        {
            if (File.Exists(FilePath))
                return JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(FilePath)) ?? new AppSettings();
        }
        catch { /* fall back to defaults */ }
        return new AppSettings();
    }

    internal static void WriteAtomically(string destination, string temp, string contents)
    {
        File.WriteAllText(temp, contents);
        File.Move(temp, destination, overwrite: true);
    }

    public void Save()
    {
        string? temp = null;
        try
        {
            var dir = Path.GetDirectoryName(FilePath)!;
            Directory.CreateDirectory(dir);
            temp = Path.Combine(dir, ".settings-" + Guid.NewGuid().ToString("N") + ".tmp");
            WriteAtomically(FilePath, temp, JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true }));
            temp = null;
        }
        catch { /* settings are a convenience; ignore failures */ }
        finally
        {
            if (temp != null)
            {
                try { File.Delete(temp); } catch { /* best effort */ }
            }
        }
    }
}
