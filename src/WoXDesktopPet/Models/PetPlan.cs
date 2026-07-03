namespace WoXDesktopPet.Models;

public sealed class PetPlan
{
    public string Name { get; init; } = "WoX";
    public string Personality { get; init; } = "gentle, playful, curious";
    public string Greeting { get; init; } = "我准备好陪你工作啦。";
    public List<string> SpeechLines { get; init; } = [];
    public List<string> PettingLines { get; init; } = [];
    public List<string> ClickLines { get; init; } = [];
    public List<string> ActionIdeas { get; init; } = [];
    public List<string> ActionPreferences { get; init; } = [];
    public string ImagePrompt { get; init; } = "";
}
