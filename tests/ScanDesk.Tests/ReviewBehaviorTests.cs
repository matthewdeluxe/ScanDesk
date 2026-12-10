using System.Text.Json;
using NAPS2.Scan;
using Xunit;

namespace ScanDesk.Tests;

public class ReviewBehaviorTests
{
    private static ScanDevice Device(Driver driver, string id, string name) =>
        new(driver, id, name, null, null);

    [Fact]
    public void Pairing_keeps_one_entry_and_prefers_wia()
    {
        var paired = ScannerPairing.Pair([
            Device(Driver.Twain, "t1", "Canon MF"),
            Device(Driver.Wia, "w1", "Canon MF"),
            Device(Driver.Wia, "w2", "Brother"),
        ]);

        Assert.Equal(2, paired.Count);

        var canon = Assert.Single(paired, c => c.Primary.Name == "Canon MF");
        Assert.Equal(Driver.Wia, canon.Primary.Driver);
        Assert.Equal(Driver.Twain, canon.Alternate!.Driver);
        Assert.Equal("Wia|w1", canon.Key);

        canon.SelectKey("Twain|t1");
        Assert.True(canon.UseAlternate);
        Assert.Equal("Twain|t1", canon.Key);
        Assert.Contains("(TWAIN)", canon.Display);

        var brother = Assert.Single(paired, c => c.Primary.Name == "Brother");
        Assert.Null(brother.Alternate);
    }

    [Fact]
    public void Pairing_keeps_two_wia_devices_that_share_a_name()
    {
        var paired = ScannerPairing.Pair([
            Device(Driver.Wia, "a", "Scanner"),
            Device(Driver.Wia, "b", "Scanner"),
        ]);

        Assert.Equal(2, paired.Count);
        Assert.All(paired, c => Assert.Null(c.Alternate));
    }

    [Fact]
    public void Blank_levels_keep_the_original_normal_thresholds()
    {
        Assert.Equal((70, 15), BlankPageLevels.Thresholds("Normal"));
        Assert.Equal((70, 15), BlankPageLevels.Thresholds(null));
        Assert.Equal((70, 8), BlankPageLevels.Thresholds("Gentle"));
        Assert.Equal((80, 25), BlankPageLevels.Thresholds("Strict"));
        Assert.True(BlankPageLevels.Thresholds("Gentle").Coverage < BlankPageLevels.Thresholds("Strict").Coverage);
    }

    [Fact]
    public void Older_settings_json_still_loads_feeder_and_normal_blanks()
    {
        const string json = """
            {
              "DeviceKey": "Wia|abc",
              "TwoSided": true,
              "ColorMode": "BW",
              "Dpi": 300,
              "Paper": "Letter",
              "SkipBlank": true,
              "Deskew": true,
              "Ocr": true
            }
            """;

        var settings = JsonSerializer.Deserialize<AppSettings>(json);
        Assert.NotNull(settings);
        Assert.Equal("Feeder", settings.Source);
        Assert.Equal("Normal", settings.BlankSensitivity);
        Assert.Equal("Feeder", settings.CurrentProfile.Source);
        Assert.False(settings.CurrentProfile.Flatbed);
    }

    [Fact]
    public void Atomic_write_replaces_the_file_and_leaves_no_temp()
    {
        var dir = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "scandesk-tests-" + Guid.NewGuid().ToString("N")));
        try
        {
            var destination = Path.Combine(dir.FullName, "settings.json");
            File.WriteAllText(destination, "old");
            var temp = Path.Combine(dir.FullName, ".settings-test.tmp");

            AppSettings.WriteAtomically(destination, temp, "new");

            Assert.Equal("new", File.ReadAllText(destination));
            Assert.False(File.Exists(temp));
            Assert.Empty(Directory.GetFiles(dir.FullName, ".settings-*"));
        }
        finally
        {
            dir.Delete(recursive: true);
        }
    }
}
