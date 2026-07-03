namespace WoXDesktopPet.Models;

public sealed class AppSettings
{
    public static readonly List<string> DefaultSpeechLines =
    [
        "我在这里，轻轻占一点点内存。",
        "摸鱼的时候记得喝水。",
        "今天也要假装很忙。",
        "右键我，可以换一张照片。",
        "我刚刚眨眼了，你看见了吗？"
    ];

    public string PetName { get; set; } = "WoX";
    public string? PhotoPath { get; set; }
    public string Personality { get; set; } = "friendly, curious, low-maintenance";
    public string ImagePrompt { get; set; } = "";
    public List<string> SpeechLines { get; set; } = [];
    public List<string> PettingLines { get; set; } = [];
    public List<string> ClickLines { get; set; } = [];
    public List<string> ActionPreferences { get; set; } = [];
    public double? Left { get; set; }
    public double? Top { get; set; }
    public double Scale { get; set; } = 1.0;
}
