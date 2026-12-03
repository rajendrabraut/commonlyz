# RISKS

### R-001 [MEDIUM] Word path unverified locally — RESOLVED 2026-12-03 (T-012)
- LibreOffice was missing on the dev PC. `pwsh eng/kamala.ps1 setup` now installs it; `kamala.ps1 test -RequireEngines`
  ran the Word tests locally (72 passed, 0 skipped), and the `kamala.yml` workflow enforces them in CI.

### R-002 [MEDIUM] Engines run with the API's OS identity — OPEN
- No OS-level sandbox (seccomp/AppContainer) yet. Mitigated by memory-safe Rust decoding, size/pixel/page limits,
  timeouts and a stripped environment. Follow-up: run engines in a container or a low-privilege account.

### R-003 [LOW] In-memory job index — OPEN (accepted)
- Results are lost on restart and not shared across instances. Single instance only (documented behaviour).

### R-004 [LOW] PDF to Word is layout-approximate — OPEN (accepted)
- Paragraphs, fonts and pictures carry over; tables and multi-column layouts are not rebuilt; scanned pages become
  pictures (no OCR).

### R-005 [LOW] WebP output is lossless only — OPEN (accepted)
- Pure-Rust encoder; for small lossy files use JPEG.

### R-006 [LOW] Upscale model provenance — OPEN (accepted)
- Third-party ONNX export; integrity enforced by SHA-256, provenance not cryptographically signed.

### R-007 [LOW] Anonymous API — OPEN (accepted)
- Protected by per-IP rate limit and size limits only; add auth if exposed publicly at scale.

### R-008 [LOW] Word tool pages don't check /v1/capabilities — RESOLVED 2026-12-03 (T-011)
- Without LibreOffice on the server, Word tools only fail after upload. Fix: tool.js reads capabilities and disables Run with a notice.
