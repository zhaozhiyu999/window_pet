# DeepSeek Integration

The app reads the API key from the `DEEPSEEK_API_KEY` environment variable.
Never write a real key into source code, `.env.example`, screenshots, or issue
reports.

## Local Development

```powershell
setx DEEPSEEK_API_KEY "your_deepseek_key_here"
```

Restart the terminal or IDE after setting the variable.

## Current Use

The WPF client calls:

```text
POST https://api.deepseek.com/chat/completions
model: deepseek-v4-pro
```

The response is requested as strict JSON and mapped into:

- name
- personality
- greeting
- speech lines
- petting lines
- click lines
- action ideas
- action preferences
- future image prompt

## Production Change

Before a public release, move this call into a backend service:

```text
desktop app -> your backend -> DeepSeek API
```

That keeps your API key hidden and lets you add rate limits, user accounts,
credit accounting, and moderation.

## Image Generation

DeepSeek V4 Pro is connected here as a text/planning model. The generated
`imagePrompt` is intended for a later image-generation provider. Do not assume
DeepSeek can directly create transparent cartoon sprites through this chat API.
