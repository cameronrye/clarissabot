<p align="center">
  <img src="src/ClarissaBot.Web/public/favicon.svg" alt="Clarissa Logo" width="120" height="120">
</p>

<p align="center">
  <a href="https://github.com/cameronrye/clarissabot/actions/workflows/ci.yml"><img src="https://github.com/cameronrye/clarissabot/actions/workflows/ci.yml/badge.svg" alt="CI"></a>
  <a href="https://github.com/cameronrye/clarissabot/blob/main/LICENSE"><img src="https://img.shields.io/badge/License-MIT-yellow.svg" alt="License: MIT"></a>
  <img src="https://img.shields.io/badge/.NET-10.0-purple.svg" alt=".NET 10">
  <img src="https://img.shields.io/badge/React-19-blue.svg" alt="React 19">
  <img src="https://img.shields.io/badge/TypeScript-5.9-blue.svg" alt="TypeScript">
</p>

# ClarissaBot

ClarissaBot is an AI-powered vehicle safety assistant that provides information from the National Highway Traffic Safety Administration (NHTSA). It helps users check vehicle recalls, safety ratings, and consumer complaints using natural language queries.

## Features

- **Recall Lookup** - Check for safety recalls on any vehicle by year, make, and model
- **Safety Ratings** - Get NCAP crash test ratings (overall, frontal, side, rollover)
- **Complaint Search** - View consumer complaints and common issues for vehicles
- **Vehicle Comparison** - Compare safety data between two vehicles
- **Streaming Responses** - Real-time streaming chat with Server-Sent Events (SSE)

## Architecture

```text
src/
├── ClarissaBot/
│   ├── ClarissaBot.Api/       # ASP.NET Core minimal API
│   ├── ClarissaBot.Core/      # Core agent logic and NHTSA tools
│   ├── ClarissaBot.Console/   # Interactive console application
│   └── ClarissaBot.Tests/     # Unit tests
└── ClarissaBot.Web/           # React + TypeScript frontend

data/
├── graders/                   # RFT grader for model fine-tuning
├── rft_training*.jsonl        # Training data (502 samples)
├── rft_validation*.jsonl      # Validation data (73 samples)
└── schema.json                # Structured output schema
```

## Prerequisites

- [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0) (or use the included `global.json`)
- [Node.js 22+](https://nodejs.org/)
- An API key for [OpenRouter](https://openrouter.ai/) or another provider with an OpenAI-compatible API

## Configuration

Settings go in `src/ClarissaBot/ClarissaBot.Api/appsettings.Local.json` (not committed) or in environment variables:

| Setting | Environment variable | Default |
|---------|----------------------|---------|
| `OpenAI:ApiKey` | `OpenAI__ApiKey` | required |
| `OpenAI:BaseUrl` | `OpenAI__BaseUrl` | `https://openrouter.ai/api/v1` |
| `OpenAI:Model` | `OpenAI__Model` | `openai/gpt-4.1-mini` |
| `ApiKey` | `API_KEY` | required outside development; the web container sends it to the API |
| `RateLimiting:PermitLimit` / `WindowSeconds` | `RateLimiting__PermitLimit` / `__WindowSeconds` | 10 requests per 60 seconds per visitor |
| `DailyLimit:PerClient` / `Total` | `DailyLimit__PerClient` / `__Total` | 60 / 300 questions per UTC day |
| `Conversations:MaxOutputTokens` | `Conversations__MaxOutputTokens` | 1200 |

Give the API key a spending limit at the provider. The daily limits are kept in memory, so a restart resets them.

## Running Locally

### Start the Backend API

```bash
cd src/ClarissaBot/ClarissaBot.Api
dotnet run
```

The API runs at `http://localhost:5080`

### Start the Frontend

```bash
cd src/ClarissaBot.Web
npm install
npm run dev
```

The frontend runs at `http://localhost:5173`

## API Endpoints

| Method | Endpoint | Description |
|--------|----------|-------------|
| POST | `/api/chat/stream` | Streaming chat via SSE |
| POST | `/api/chat` | Non-streaming chat |
| DELETE | `/api/chat/{conversationId}` | Clear a conversation |
| GET | `/api/health` | Health check |

### Chat Request

```json
{
  "message": "Are there any recalls on the 2020 Tesla Model 3?",
  "conversationId": "optional-conversation-id"
}
```

## NHTSA Tools

The agent uses function calling with the following tools:

- `check_recalls` - Get recalls by vehicle year/make/model
- `get_complaints` - Get consumer complaints
- `get_safety_rating` - Get NCAP safety ratings
- `decode_vin` - Decode VIN to get vehicle details
- `check_investigations` - Check open NHTSA safety investigations

## Running Tests

```bash
cd src/ClarissaBot
dotnet test
```

## Deployment

[bot.clarissa.run](https://bot.clarissa.run) runs as two containers in one Podman pod, behind Caddy and a Cloudflare Tunnel:

```bash
podman build --format docker -t clarissabot_api -f src/ClarissaBot/ClarissaBot.Api/Dockerfile src/ClarissaBot
podman build --format docker -t clarissabot_web src/ClarissaBot.Web
```

- The web container listens on port 8080 and forwards `/api` to `API_URL` (default `http://127.0.0.1:5080`), adding `API_KEY`.
- The API listens on `ASPNETCORE_URLS` and needs the same `API_KEY`. Do not publish its port.
- Visitors are told apart by the `CF-Connecting-IP` header, so only accept traffic that comes through Cloudflare.
- Both containers run without root and with a read-only file system. The web container needs a writable `/tmp` and `/etc/nginx/conf.d`.

The bot first ran on Azure Container Apps with Azure OpenAI. That version, with its Bicep templates and deploy workflows, is kept in the history: [last Azure version](https://github.com/cameronrye/clarissabot/tree/0c23516f08be133d243ca42dad57c6ae60b2e5f2).

## Fine-Tuning (RFT)

The `data/` directory contains training data and graders for Reinforcement Fine-Tuning on Azure OpenAI.

## License

MIT

---

Made with ❤️ by [Cameron Rye](https://rye.dev)