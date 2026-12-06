# Family AI

Family AI is the first Dennis application: a private AI personality and voice conversation
app for authorized adults, powered by ElevenLabs (when configured).

Route: `/apps/family-ai` · Module key: `family-ai` · Project: `src/Dennis.Modules.FamilyAI`

## Concepts

### Personalities

Owner-configured, fictional AI characters with name, avatar (initials + color), description,
behavioral instructions, speaking style, interests, humor, typical phrases, preferred language,
optional ElevenLabs Voice ID (text-to-speech) and optional ElevenLabs Agent ID (live
conversations). Personalities are **always presented as AI** (visible AI badge) and never as
statements from real people. The data model has no fixed number of personalities.

Voice policy:

- Only the owner can associate voice/agent identifiers; ordinary clients can never supply them.
- A voice based on a real person requires that person to be an adult and an explicit consent
  note describing how informed authorization was obtained (enforced in the admin form).
- Voices of minors are not permitted. Family AI is restricted to authorized adult users,
  consistent with ElevenLabs policies.

### Conversation modes

| Mode | Status | Behavior |
| --- | --- | --- |
| Enskild chatt (Individual) | ✅ implemented | Direct chat with one chosen personality. |
| Familjechatt (Family Chat) | ✅ implemented | The orchestration logic picks the responding personality (interest-keyword match, random fallback). |
| Diskussion (Discussion) | ✅ implemented | Several personalities reply in one round, bounded by `UsageLimits:MaxDiscussionTurns`. |
| Slumpa (Random) | ✅ implemented | A random enabled personality is bound to the conversation. |
| Live-samtal (Live) | 🧪 feature-flagged | Realtime voice via ElevenLabs agents + signed URLs; disabled unless `ElevenLabs:LiveConversationsEnabled=true` and the personality has an Agent ID. |

Speaker attribution always comes from the application's own orchestration — the UI never
guesses who is speaking.

### Chat providers

`IChatProvider` abstracts reply generation:

- **OpenAiChatProvider** — real text replies through an OpenAI-compatible Chat Completions API
  (`FamilyAI:Chat:ApiKey`, `Model`, `BaseUrl`). Always preferred when configured. Errors are
  shown to the user as sanitized Swedish messages; nothing is saved on failure.
- **MockChatProvider** — development & automated tests only (`Development` environment, or
  `FamilyAI:UseMockChat=true` in a non-Production environment — never in Production). Clearly
  labeled in the UI ("Utvecklingsläge – svaren är simulerade") and inside each reply.
- **UnavailableChatProvider** — production default when nothing is configured: the UI shows an
  informative unavailable state instead of fabricated responses.

### Personality prompt

`PersonalityPromptBuilder` turns a personality (instructions, speaking style, interests, humor,
typical phrases, language) into one system prompt shared by text chat and live voice agents.
Fixed rules are always added: the personality is an AI, answers in the preferred language,
admits uncertainty, and keeps voice answers short and spoken (text answers as plain text).

### Voice playback (TTS)

Assistant messages from personalities with an approved Voice ID get a play button. Audio is
synthesized server-side (`POST`-free, authorized `GET /apps/family-ai/api/messages/{id}/audio`),
streamed to the browser as a blob and never cached by the service worker. Mobile autoplay
restrictions are handled by only playing on explicit user interaction.

### Live conversations (experimental)

When enabled, the browser requests microphone access, the backend validates portal + Family AI
authorization and issues a **short-lived signed URL** for the personality's private agent
(`GET /v1/convai/conversation/get-signed-url`). The official `@elevenlabs/client` library then
runs the realtime session. Mute/end controls and connection status are provided. The CSP only
allows ElevenLabs endpoints when this feature flag is on.

## Privacy

- Conversations are strictly per-user; cross-user access is rejected at the query level and
  covered by integration tests.
- Users can delete their own conversations (cascade deletes messages).
- Raw audio is never persisted by the application; TTS audio is generated on demand and sent
  directly to the client. Note: ElevenLabs may retain data provider-side according to their
  policies — review your ElevenLabs account settings for retention controls.
- Conversation content never appears in logs or audit events.

## Cost controls (`UsageLimits` configuration)

| Setting | Default | Purpose |
| --- | --- | --- |
| `MaxMessageLength` | 2000 | Max characters per user message |
| `MaxResponseLength` | 2000 | Max generated reply length |
| `MaxDiscussionTurns` | 6 | AI turns per discussion round |
| `MaxMessagesPerMinute` | 20 | Per-user chat rate limit |
| `MaxTtsCharactersPerDay` | 20000 | Per-user daily TTS cap (local estimate — **not** provider billing) |
| `MaxLiveSessionSeconds` | 600 | Intended live session cap |
| `MaxConcurrentSessionsPerUser` | 1 | Live session concurrency |

Local usage measurements are estimates; actual billing comes solely from the ElevenLabs
dashboard. No paid API calls happen in automated tests.

## Enabling ElevenLabs

1. Create an API key in the ElevenLabs dashboard.
2. Set `ElevenLabs__ApiKey` and `ElevenLabs__Enabled=true` (user-secrets locally, environment
   variables in production).
3. Check `/admin/integrations` — the owner status page verifies connectivity.
4. Edit a personality: the voice dropdown now lists the account's voices (`GET /v2/voices`).
5. For live conversations: keep "Låt dennis skapa och uppdatera live-agenten i ElevenLabs"
   checked and save the personality. The app then creates (or updates) a **private** agent
   (`POST /v1/convai/agents/create`, `PATCH /v1/convai/agents/{id}`) with the personality
   prompt, voice, language, `ElevenLabs:AgentLlm`, `max_duration_seconds =
   UsageLimits:MaxLiveSessionSeconds`, signed-URL auth, call limits
   (`AgentConcurrencyLimit`, `AgentDailyLimit`) and voice recording disabled. Finally set
   `ElevenLabs__LiveConversationsEnabled=true`. Uncheck the box to link a hand-built agent by
   ID instead (the app will then never modify it). Deleting a personality does not delete its
   agent in ElevenLabs.

### Approved voice workflow (no direct cloning in-app)

The application deliberately does not upload or clone voices (agents are managed in-app, voices
are not). To add a voice:

1. Create/clone the voice in the ElevenLabs dashboard (observing their consent and ownership
   requirements — Instant/Professional Voice Cloning rules apply).
2. For a real adult's voice, record informed consent and note it on the personality.
3. Select the voice on the personality (or paste the Voice ID).

## API surface (all require authentication + `AppAccess:family-ai`)

| Endpoint | Description |
| --- | --- |
| `GET  /apps/family-ai/api/status` | Feature availability for the UI |
| `GET  /apps/family-ai/api/personalities` | Enabled personalities |
| `GET/POST /apps/family-ai/api/conversations` | List / create conversations |
| `GET/POST /apps/family-ai/api/conversations/{id}/messages` | Read / send messages |
| `DELETE /apps/family-ai/api/conversations/{id}` | Delete own conversation |
| `GET  /apps/family-ai/api/messages/{id}/audio` | Server-side TTS for own messages |
| `POST /apps/family-ai/api/live/session` | Short-lived signed URL for live mode |

Mutating endpoints additionally validate the antiforgery header.
