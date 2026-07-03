using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.IO;
using System.Text.Json;
using WoXDesktopPet.Models;

namespace WoXDesktopPet.Services;

public sealed class DeepSeekPetPlanner
{
    private const string Endpoint = "https://api.deepseek.com/chat/completions";
    private const string Model = "deepseek-v4-pro";

    private readonly HttpClient _httpClient = new();

    public async Task<PetPlan> CreatePlanAsync(string? photoPath, string? currentName, CancellationToken cancellationToken)
    {
        var apiKey = Environment.GetEnvironmentVariable("DEEPSEEK_API_KEY");
        if (string.IsNullOrWhiteSpace(apiKey))
        {
            throw new MissingApiKeyException();
        }

        using var request = new HttpRequestMessage(HttpMethod.Post, Endpoint);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);

        var fileHint = string.IsNullOrWhiteSpace(photoPath)
            ? "No pet photo has been imported yet."
            : $"Imported pet photo file name: {Path.GetFileName(photoPath)}.";

        var body = new
        {
            model = Model,
            messages = new object[]
            {
                new
                {
                    role = "system",
                    content = """
                    You design lightweight Windows desktop pets. Return strict json only.
                    The json schema is:
                    {
                      "name": "short pet name, 2-8 characters",
                      "personality": "one short phrase",
                      "greeting": "one cute Chinese sentence",
                      "speechLines": ["Chinese sentence", "Chinese sentence", "Chinese sentence", "Chinese sentence"],
                      "pettingLines": ["Chinese sentence for gentle mouse hover", "Chinese sentence"],
                      "clickLines": ["Chinese sentence for a playful click", "Chinese sentence"],
                      "actionIdeas": ["short animation idea", "short animation idea", "short animation idea"],
                      "actionPreferences": ["jump", "wiggle", "blink", "nap"],
                      "imagePrompt": "English prompt for a transparent-background cute cartoon pet asset"
                    }
                    Keep it cozy, not noisy. Avoid marketing language.
                    """
                },
                new
                {
                    role = "user",
                    content = $"Current pet name: {currentName ?? "WoX"}. {fileHint} Please create one json pet plan for this desktop pet MVP."
                }
            },
            response_format = new { type = "json_object" },
            max_tokens = 700,
            temperature = 0.85,
            stream = false
        };

        request.Content = JsonContent.Create(body);

        using var response = await _httpClient.SendAsync(request, cancellationToken);
        var responseText = await response.Content.ReadAsStringAsync(cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            throw new InvalidOperationException($"HTTP {(int)response.StatusCode}: {TrimForUi(responseText)}");
        }

        using var document = JsonDocument.Parse(responseText);
        var content = document.RootElement
            .GetProperty("choices")[0]
            .GetProperty("message")
            .GetProperty("content")
            .GetString();

        if (string.IsNullOrWhiteSpace(content))
        {
            throw new InvalidOperationException("empty model response");
        }

        return ParsePlan(content);
    }

    private static PetPlan ParsePlan(string content)
    {
        var json = ExtractJsonObject(content);
        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;

        return new PetPlan
        {
            Name = ReadString(root, "name", "WoX"),
            Personality = ReadString(root, "personality", "gentle, playful, curious"),
            Greeting = ReadString(root, "greeting", "我准备好陪你工作啦。"),
            SpeechLines = ReadStringArray(root, "speechLines"),
            PettingLines = ReadStringArray(root, "pettingLines"),
            ClickLines = ReadStringArray(root, "clickLines"),
            ActionIdeas = ReadStringArray(root, "actionIdeas"),
            ActionPreferences = ReadStringArray(root, "actionPreferences"),
            ImagePrompt = ReadString(root, "imagePrompt", "")
        };
    }

    private static string ExtractJsonObject(string text)
    {
        var start = text.IndexOf('{');
        var end = text.LastIndexOf('}');
        if (start < 0 || end <= start)
        {
            throw new InvalidOperationException("model did not return a json object");
        }

        return text[start..(end + 1)];
    }

    private static string ReadString(JsonElement root, string propertyName, string fallback)
    {
        return root.TryGetProperty(propertyName, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString() ?? fallback
            : fallback;
    }

    private static List<string> ReadStringArray(JsonElement root, string propertyName)
    {
        if (!root.TryGetProperty(propertyName, out var value) || value.ValueKind != JsonValueKind.Array)
        {
            return [];
        }

        var result = new List<string>();
        foreach (var item in value.EnumerateArray())
        {
            if (item.ValueKind == JsonValueKind.String)
            {
                var line = item.GetString();
                if (!string.IsNullOrWhiteSpace(line))
                {
                    result.Add(line);
                }
            }
        }

        return result;
    }

    private static string TrimForUi(string text)
    {
        text = text.Trim();
        return text.Length <= 180 ? text : text[..180] + "...";
    }
}

public sealed class MissingApiKeyException : Exception
{
    public MissingApiKeyException()
        : base("DEEPSEEK_API_KEY is not set")
    {
    }
}
