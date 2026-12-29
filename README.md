# Wound AI (.NET)

First-aid guidance from a wound photo. **Not a diagnosis tool.**

## Quick start (web app)
```bash
cd src/WoundAI.Api
dotnet run
# open http://localhost:5080
```
The web app is served by the API itself (no Node needed). See `web/README.md` to change it.

```
web/                 Angular web app (built into src/WoundAI.Api/wwwroot)
training/             Python: train + export the model (PyTorch -> ONNX)
src/WoundAI.Core/     Pure C#: triage rules, confidence logic, measurement, trend, quality, prompts (no NuGet deps)
src/WoundAI.Api/      ASP.NET Core 8: auth, cases, ONNX inference, chat, PDF report, feedback, admin
tests/                xUnit tests for Core
mobile/               .NET MAUI app (overlay + setup script)
```

## 0. Do this first
Revoke the OpenAI key that was hardcoded in `Wound AI.py` and in the Colab notebook. Secrets only ever go in environment variables / user-secrets.

## 1. Train and export the model
See `training/README.md`. When done, copy `wound_classifier.onnx` and `model_meta.json` into `src/WoundAI.Api/model/`.
(The API starts without them; `/api/analyze` just returns 503 until the model exists.)

## 2. Run the API
```bash
cd src/WoundAI.Api
# optional: the AI chat. Without a key the chat falls back to a safe canned reply.
dotnet user-secrets init
dotnet user-secrets set "Llm:ApiKey" "<your key>"
dotnet run                      # http://localhost:5080  (Swagger at /swagger in Development)
```
Check `http://localhost:5080/api/health`: it reports whether the model and LLM are loaded.

## 3. Run the mobile app on a simulator
```bash
cd mobile && ./setup-mobile.sh       # creates mobile/WoundAI.Mobile from the MAUI template + our code
cd WoundAI.Mobile
dotnet build -t:Run -f net8.0-ios    # use net9.0-ios / net10.0-ios if that's the SDK you have
```
Or open `mobile/WoundAI.Mobile` in VS Code (.NET MAUI extension) and pick a simulator, same as for the RPI app.

- **iOS Simulator has no camera.** Use *Choose photo*, and drag wound images onto the simulator window to add them to its Photos app.
- iOS Simulator and the API share `localhost`. Android emulator uses `http://10.0.2.2:5080`. A real phone needs your computer's LAN IP, set in **Settings > Server address**.

## 4. Docker (deploy)
```bash
echo "JWT_KEY=$(openssl rand -hex 32)" > .env     # + LLM_API_KEY, ADMIN_KEY if wanted
docker compose up --build
```
Put it behind HTTPS (e.g. a reverse proxy) before real users touch it. The dev setup uses plain http.

## Features
| Area | What's there |
|---|---|
| Safety | Deterministic triage (emergency / see doctor / home care) from the user's answers; the model label can only *raise* urgency; low-confidence and "not a wound" handling; blur/dark/small photo checks |
| Care | Guided first-aid steps with timers and read-aloud; call-emergency and find-urgent-care buttons |
| Tracking | Wound timeline per case, coin-referenced size measurement, healing trend (improving / stalled / worsening), sparkline, PDF report |
| AI | Context-aware chat (knows the classification, triage and trend), "what the AI looked at" heatmap (CAM) |
| Privacy | Photos are re-encoded with EXIF/GPS stripped; delete a wound or the whole account (removes images too); consent-based feedback queue |
| Ops | JWT auth, rate limits, admin stats + review queue (`X-Admin-Key`), Dockerfile, CI workflow |

## What was and wasn't verified
- **Verified by running:** the whole `WoundAI.Core` library (39 checks on triage rules, confidence, measurement math, trend, image-quality, password hashing, prompts). `dotnet test tests/WoundAI.Core.Tests` runs the same cases as xUnit.
- **Syntax-checked only:** all API and mobile C# (parsed with Roslyn, 0 errors) and all XAML (well-formed). They have **not been compiled or run**, because the build environment couldn't reach NuGet or the MAUI workload. Expect a few small compile fixes (package versions, an API signature) on first build. Send me the errors and I'll fix them.
- **Not run at all:** the Python training pipeline (no dataset/PyTorch here), and real inference. After export, compare a few photos between Python and the API; resize filters differ slightly between PIL and ImageSharp.

## Not built yet (needs data or a decision)
- Wound **segmentation** and an **infection classifier**: need labeled masks / images. The manual outline + symptom questions cover the need meanwhile.
- **Offline on-device inference** (ONNX Runtime Mobile in MAUI) and **multi-language UI**; the chat already replies in the user's language.
- Angular/Blazor web client, admin dashboard UI, push-notification reminders to re-photograph.
- Before real users: HTTPS, EF migrations (the app uses `EnsureCreated`), a privacy policy, and a review of medical-device / HIPAA obligations.

## Known issue: ImageSharp advisories (Oct 2026)
`SixLabors.ImageSharp` 3.1.x has no patched release (fixed in 4.x, which has its own license terms). Until you upgrade or swap libraries,
`ImageStore.Prepare` only decodes JPEG/PNG from uploads and caps image size. Resolve this before exposing the API publicly.

## Runtime
The API targets net8.0 and has `<RollForward>Major</RollForward>`, so it also runs on a machine that only has the .NET 9/10 runtime.

## v3 changes
- **Demo mode (dev only):** with no trained model installed, the API in Development serves clearly-labelled simulated predictions
  (`Model:Demo` in `appsettings.Development.json`). The app shows a "Demo mode" banner. It never runs in Production and switches off
  automatically once real model files are in `src/WoundAI.Api/model/`.
- **New look:** teal theme with light/dark support, cards, tab icons, consistent buttons.
- **Home dashboard:** greeting, one-tap "Start a check", always-visible emergency button, "needs attention" alert for worsening / urgent wounds.
- **First-run safety screen:** the user must acknowledge "not medical advice" before using the app.
- **Result screen:** urgency card with reasons, confidence bars for each candidate, heatmap toggle, quality tips.
- **Chat:** tap-to-ask suggestion chips; **haptic** feedback when an analysis finishes.
- To update an existing mobile project: `cd mobile && ./apply-overlay.sh`.

## v4 changes (research-driven)
- **Healing trend now follows the literature.** The old rules were my own guesses. Now: growth since the last photo > 15% => worsening
  (a noise guard); about 4 weeks in, < 50% area reduction => "have it reviewed" (the benchmark used for chronic ulcers, derived mostly
  from neuropathic foot ulcers, so it is a nudge, not a verdict); 2 weeks with no shrinkage => stalled.
- **Auto-outline + measure:** train the segmenter (`training/README.md`), copy two files into `src/WoundAI.Api/model/`, then in the app's
  *Measure size* screen tap **Auto-outline**. In Development without a model, a clearly-labelled demo outline appears. You still tap the coin
  edges for scale, and can redraw the outline.
- **Symptom diary:** pain (0-10), note and "dressing changed" per check; rising or severe pain raises an alert; all of it goes into the PDF.
  The database upgrades itself (new columns are added on start; existing data is kept).
- **Check reminders on Home:** "photo check due" per wound (24 h if urgent or not healing, else 48 h). These are simple reminders, not clinical orders.
- **Then and now:** first vs latest photo side by side on each wound.
- **Body location** when creating a wound.
- **Dataset audit** (`training/src/audit_dataset.py`): class balance, photo quality, rough skin-tone mix.

Verified by running: all of `WoundAI.Core` (68 checks: triage, trend milestones, diary alerts, scheduling, outline-from-mask accuracy,
simplification, outline-to-cm² end to end), the segmentation metrics, the audit script on synthetic data, and the database-upgrade SQL on SQLite.
Not run: the API and mobile code (syntax-checked only), and training (no GPU, data or PyTorch here).


## v5: web app
The mobile app is replaced by a responsive web app (`web/`), served by the API at `/`. It has the same features as the mobile app and more:
dashboard with attention and due-check callouts and photo thumbnails, drag-and-drop or camera upload with a progress overlay, urgency hero,
guided first aid with timer ring and read-aloud, interactive size measuring (drag points, auto-outline, live area), healing and pain charts with
the 4-week benchmark line, before/after slider, timeline, chat, PDF download, light/dark themes, and an account page with service status.
Verified by running: 22 unit tests, a real-browser walkthrough of every screen (desktop, phone, dark), an axe-core accessibility audit (0 violations),
and a strict Content-Security-Policy check (0 violations). The browser tests ran against a mock of the API; the .NET API changes
(static hosting, headers, `LatestEntryId`) are syntax-checked only. The mobile app code is still in `mobile/` but is no longer the focus.

## v6: new visual design + choose your chat provider
Paper-and-ink design (Newsreader / Instrument Sans / IBM Plex Mono), ledger-style dashboard with size sparklines, new logo and sign-in page.

Chat works with Anthropic (default) or any OpenAI-compatible endpoint. Keep the key out of code:
```bash
cd src/WoundAI.Api
dotnet user-secrets init
dotnet user-secrets set "Llm:Provider" "openai"
dotnet user-secrets set "Llm:BaseUrl" "https://YOUR-PROVIDER/v1"     # omit for api.openai.com
dotnet user-secrets set "Llm:Model"   "YOUR-MODEL-NAME"
dotnet user-secrets set "Llm:ApiKey"  "YOUR-KEY"
```
Only the message text and a short case summary are sent to the provider, never photos.
