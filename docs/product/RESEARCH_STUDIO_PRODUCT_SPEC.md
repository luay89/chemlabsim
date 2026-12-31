# ChemLabSim Research Studio

## Product model

ChemLabSim uses a free-first model. Core chemistry education and local simulation remain useful without an account, API key, subscription, or network connection. Paid features purchase additional cloud research capacity, not access to basic experiments.

### Free Lab
- Local interactive experiments and the existing chemistry simulation engine.
- Reaction database discovery and matching.
- Basic result interpretation, conditions and safety notes already present in the database.
- Guided experiments and local Research Notebook.
- No cloud charge and no AI-generated chemistry claims.

### Research Credits
- One-off, consumable credit packs for advanced cloud analyses.
- Before a request is submitted, show the estimated credit cost and ask for confirmation.
- Deduct credits only after a successful response; failed, cancelled or timed-out requests must not consume credits.
- Initial pack sizes are product hypotheses (20 / 60 / 150), not published prices. Final credit price per analysis must be based on measured provider cost, platform fees and a margin policy.

### Research Pro
- Optional monthly subscription for frequent researchers.
- Monthly included analysis allowance, expanded report and comparison tools, and priority processing.
- Must not silently replace or auto-renew a consumable credit purchase. Subscription entitlement and expiry are verified server-side.

## Research Studio sections

1. **Discover** — natural-language search over the verified local reaction database. Results identify the source as a database record and include the recorded equation, observations and evidence. The Load in Lab action sends reagents to the existing LabInputController and lets the existing chemistry engine evaluate the experiment.
2. **Analysis** — displays local, recorded reaction information today. Cloud molecular explanations, comparisons and research hypotheses remain clearly marked unavailable until backend setup and validation.
3. **Notebook** — locally saved reaction IDs. This first implementation is device-local; cloud sync and export are later features.
4. **Credits** — explains Free, Research Credits and Research Pro. Purchase controls remain disabled until Apple/Google billing and server entitlements are implemented.
5. **Lab Assistant** — existing contextual assistant is retained in the Research navigation area.

## Evidence and safety policy

- The database and deterministic chemistry engine are authoritative for simulated reactions and outcomes.
- AI output is advisory. It cannot create a reaction record, override conservation checks, or present a hypothesis as established fact.
- Label outputs as database-recorded, calculated by the engine, model-generated hypothesis, or externally validated. Keep evidence and uncertainty visible.
- Novelty requires literature review and real-world validation; the model cannot certify that a reaction is unprecedented.
- High-risk chemistry is restricted to virtual educational simulation. Do not provide actionable real-world synthesis or hazardous mixing instructions.
- Safety review and reaction validation are required before any candidate is allowed into the simulator.

## Secure AI architecture

- Unity calls an application-owned backend. The mobile client must never contain an OpenAI, Anthropic or other model-provider secret.
- Provider credentials live only in backend secret storage / environment variables.
- The backend validates user identity, purchase entitlement and remaining credits before calling a model.
- The backend enforces rate limits, request-size limits, model allowlists, timeouts and per-user spending caps.
- The backend records request IDs, model, token usage, credit charge, latency and safety decision without storing unnecessary personal data.
- API responses are structured and versioned. The Unity client validates every returned field before rendering.
- Model output cannot execute code, access the Unity project or change local chemistry data.

## Owner setup remaining

1. Select and fund the model-provider API account.
2. Add the provider key to backend secret storage (never to Unity, Git, an app config asset or a mobile build).
3. Deploy the backend and configure the public HTTPS base URL.
4. Configure identity / app attestation and rate limits.
5. Configure App Store Connect and Google Play Billing product IDs and server receipt validation.
6. Set actual prices and credit costs after measuring model spend.
7. Test purchase, restore, refund, expiry, failed request and offline behaviour on iOS and Android.

## Release gates

- No paid UI may imply that a purchase works until billing products and backend entitlements are live.
- No cloud analysis may be enabled until the API key is present on the server and authenticated requests are tested.
- Never merge an editor upgrade until Unity compilation, EditMode tests, iOS export, Xcode archive and a real-device smoke test pass.
