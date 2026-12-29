# Wound AI web app (Angular)

A responsive web client for the Wound AI API. It works on desktop and on a phone's browser (the "Take photo" button opens the camera).
The built app is committed in `../src/WoundAI.Api/wwwroot`, so **you don't need Node to run it**. Start the API and open <http://localhost:5080>.

```bash
cd ../src/WoundAI.Api && dotnet run          # then open http://localhost:5080
```

## Changing the web app (needs Node 20+)
```bash
cd web
npm install
npm run mock      # terminal 1: a fake API with seeded wounds and photos on :5080 (no .NET needed)
npm start         # terminal 2: dev server on :4200 with live reload; proxies /api to :5080
npm test          # unit tests
npm run build     # production build, written straight into ../src/WoundAI.Api/wwwroot
```
Mock-API tips: `EMPTY=1 npm run mock` starts with no wounds. `DELAY=0 npm run mock` removes the artificial latency.

## How it is built
- Angular 22, standalone components, signals, zoneless change detection. Lazy-loaded routes.
- Design system in `src/styles.css`: tokens for light and dark, Manrope (headings) and Inter (body), self-hosted, Latin subsets only.
- Authenticated photos are fetched as blobs (`ImageService`), so no token ever goes in a URL.
- Photos are downscaled and re-encoded to JPEG in the browser before upload (fast, and location metadata never leaves the device).
- Strict Content-Security-Policy and security headers are set by the API (`Program.cs`). The app uses no inline scripts, external fonts or CDNs.
- Checked with axe-core: 0 violations across every screen in light and dark. Keyboard operable, reduced-motion aware, `<dialog>`-based modals.

## Structure
```
src/app/core      models, API client, auth, theme, toasts, image handling, interceptor, guards
src/app/shared    icons, charts, before/after slider, first-aid stepper, measuring tool, modal
src/app/pages     login, consent, dashboard, check, result, wound, chat, account
```
