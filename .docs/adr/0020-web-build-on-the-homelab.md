# ADR 0020: Web build published on the homelab

- Status: Accepted (extends the v1 platform scope of ADR 0003)
- Date: 2026-12-23

## Context

A link is the easiest way to let people play. The author's home server already publishes apps at `*.cabraljv.dev`, but it cannot build Unity projects: the Editor needs a license and more memory than the server has free.

## Decision

- v1 also ships a WebGL build at `https://gatan.cabraljv.dev`. Windows stays the reference platform.
- Publishing a release builds it on a GitHub runner with GameCI; a self-hosted runner packs the result into an nginx image and starts it. The server side lives in `cabraljv/homelab`.
- The web player uses the Mobile quality level, a full-window template, and gzip (the LAN address is plain HTTP, where browsers refuse Brotli).

## Consequences

- Code must avoid what the browser lacks: threads, synchronous Addressables or Localization loading (`GameSettings.WaitForLocales`), and quitting.
- Saves live in the browser (`PlayerPrefs` in IndexedDB), one per address and browser.
- The Unity license is a repository secret, and each build uses GitHub Actions minutes.
