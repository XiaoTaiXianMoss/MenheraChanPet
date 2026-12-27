using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace MenheraChanPet;

/// <summary>User preferences persisted as JSON under %AppData%/MenheraChanPet.</summary>
public sealed class PetSettings
{
    public bool AutoRotate { get; set; } = true;
    public int IntervalSec { get; set; } = 6;
    public bool ShowBubble { get; set; } = true;
    public int CurrentExpression { get; set; } = Expressions.DefaultIndex;
    public double PosX { get; set; }
    public double PosY { get; set; }
    public bool HasPos { get; set; }
    public double PetSize { get; set; } = 220;
    public double BubbleWidth { get; set; } = 220;

    [JsonIgnore]
    public int ClampedInterval => Math.Clamp(IntervalSec, 3, 30);

    [JsonIgnore]
    public double ClampedPetSize => Math.Clamp(PetSize, 120, 400);

    [JsonIgnore]
    public double ClampedBubbleWidth => Math.Clamp(BubbleWidth, 150, 360);

    [JsonIgnore]
    public double ClampedBubbleHeight => ClampedBubbleWidth / 3.0;

    public static string FilePath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "MenheraChanPet", "settings.json");

    public static PetSettings Load()
    {
        try
        {
            if (!File.Exists(FilePath)) return new PetSettings();
            var json = File.ReadAllText(FilePath);
            return JsonSerializer.Deserialize<PetSettings>(json) ?? new PetSettings();
        }
        catch
        {
            return new PetSettings();
        }
    }

    public void Save()
    {
        try
        {
            var dir = Path.GetDirectoryName(FilePath);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            IntervalSec = ClampedInterval;
            PetSize = ClampedPetSize;
            BubbleWidth = ClampedBubbleWidth;
            CurrentExpression = Expressions.Clamp(CurrentExpression);
            var json = JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true });
            File.WriteAllText(FilePath, json);
        }
        catch
        {
            // Settings persistence is best-effort.
        }
    }
}
