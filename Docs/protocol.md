# Praxis Wire Protocol v2

Pure .NET implementation (`Packages/com.praxis.runtime/Transport/`), shared with the CLI by source.

## Framing

```
[4-byte little-endian int32 length][UTF-8 JSON payload]
```

Max frame 8 MB. Length framing ensures large results are never corrupted by TCP segmentation.

## Ports

| Purpose | Default |
|---|---|
| TCP eval | 9977 |
| UDP discovery | 9978 |

## Handshake

On connect the server immediately pushes `hello`:

```json
{ "t":"hello", "v":1, "device":"Pixel 7", "app":"MyGame", "appVersion":"1.2.3",
  "unity":"2022.3.62f2c1", "platform":"Android", "pid":12345,
  "token_required":true, "nonce":"9f3c…" }
```

The client checks `v` (protocol version); a mismatch is an error asking the older side to update. If `token_required` is true, the server includes a fresh per-connection `nonce` and the client must send `auth` first (see [Authentication](#authentication)).

## Messages

Requests (client → server) carry `t` (type) and `id` (client-generated, echoed):

| `t` | Payload | Notes |
|---|---|---|
| `eval` | `expr`, `options{timeoutMs, maxResultChars, scope}` | Evaluate a submission |
| `ping` | — | Liveness probe (never gated by auth) |
| `auth` | `proof` | Authenticate: `proof = HMAC-SHA256(token, hello.nonce)` (only when token_required) |
| `complete` | `text`, `limit` | Completion (caret at end of text) |
| `watch` | `expr`, `intervalMs`, `durationMs` | Begin observing; server streams samples |
| `unwatch` | — | End observation early |

Responses / events (server → client):

| `t` | Payload |
|---|---|
| `result` | `ok`, `hasReturn`, `result`, `resultType`, `elapsedMs`, `error{kind,message,position,stack}` |
| `pong` | `id` |
| `authResult` | `ok`, `message` |
| `completeResult` | `items[]{label,kind,insert}` |
| `sample` | `seq`, `ok`, `result`, `elapsedMs`, `error`, `final` (observation event) |

`hasReturn:false` denotes a void call or pure statement. Error `kind`: `SyntaxError` / `BindError` / `EvalError` / `Timeout` / `AuthRequired` / `Internal`.

## UDP discovery

The client sends one datagram to broadcast `255.255.255.255:9978` **and** multicast `239.255.99.77:9978` (corporate networks often block one), payload `{"t":"praxis-discover","v":1}`. The server replies unicast to the source endpoint:

```json
{ "t":"praxis-announce", "v":1, "device":"…", "ip":"192.168.1.5", "port":9977, "app":"…", "platform":"Android" }
```

When UDP is fully blocked, the CLI offers an explicit TCP-connect sweep: `praxis discover --scan 192.168.1.0/24`.

## Authentication

When `PraxisServiceConfig.Token` is set, every message except `ping` is rejected with `AuthRequired` until `auth` succeeds.

Auth is **challenge-response** — the token never travels the wire:

1. On connect the server generates a random 128-bit `nonce` and includes it in `hello`.
2. The client computes `proof = HMAC-SHA256(key = token, message = nonce)` (lowercase hex) and sends `auth{proof}`.
3. The server recomputes the expected proof from its own token and the nonce it issued, and compares in constant time. On success it replies `authResult{ok:true}`; otherwise `authResult{ok:false}`.

A passive sniffer sees only the nonce and the proof, neither of which discloses the token; because the nonce is per-connection, a captured proof cannot be replayed against a different connection. After **3** failed attempts the server drops the connection (lockout).

This is authentication, not confidentiality — the channel is still plaintext with no TLS. It is a guard against casual access on a shared LAN, not a substitute for network isolation. Prefer the default loopback bind (see [integration guide](integration-guide.md#security)); only expose to the LAN with a token set.

## Observation (watch)

After a `watch` request the server re-evaluates `expr` every `intervalMs` (reusing the eval handler, so it runs on the host main thread) and pushes `sample` events. When `durationMs` elapses it pushes a final `sample` with `final:true` and unregisters the watch. Client `unwatch` or disconnect also ends it. Multiple watches/connections are independent.
