# Feval2 线协议 v2

纯 .NET 实现（`Packages/com.ecs.feval/Transport/`），与 CLI 源码共享。设计上修复了旧 Feval 协议无分帧的致命缺陷。

## 分帧

```
[4 字节小端 int32 长度][UTF-8 JSON 负载]
```

单帧上限 8 MB。长度分帧确保大结果不会因 TCP 分段而损坏（旧协议裸 UTF-8 无分帧，大结果损坏正是它的核心缺陷）。

## 端口

| 用途 | 默认端口 |
|---|---|
| TCP 求值 | 9977 |
| UDP 发现 | 9978 |

（避开旧 feval 的 9999/11111/11112，可同机共存。）

## 握手

连接后服务端立即推送 `hello`：

```json
{ "t":"hello", "v":1, "device":"vivo V2166A", "app":"MyGame", "appVersion":"1.2.3",
  "unity":"2022.3.62f2c1", "platform":"Android", "pid":12345, "token_required":false }
```

客户端校验 `v`（协议版本）；不匹配即报错要求更新较旧一端。若 `token_required` 为真，客户端须先发 `auth`。

## 消息

请求（client → server），均带 `t`（类型）和 `id`（客户端生成、回显）：

| `t` | 载荷 | 说明 |
|---|---|---|
| `eval` | `expr`, `options{timeoutMs, maxResultChars, scope}` | 求值一段提交 |
| `ping` | — | 存活探测（无需认证） |
| `auth` | `token` | 认证（仅当 token_required） |
| `complete` | `text`, `limit` | 补全（光标在 text 末尾） |
| `watch` | `expr`, `intervalMs`, `durationMs` | 开始观察，服务端周期推 sample |
| `unwatch` | — | 提前结束观察 |

响应 / 事件（server → client）：

| `t` | 载荷 |
|---|---|
| `result` | `ok`, `hasReturn`, `result`, `resultType`, `elapsedMs`, `error{kind,message,position,stack}` |
| `pong` | `id` |
| `authResult` | `ok`, `message` |
| `completeResult` | `items[]{label,kind,insert}` |
| `sample` | `seq`, `ok`, `result`, `elapsedMs`, `error`, `final`（观察事件） |

`hasReturn:false` 表示 void 调用或纯语句（取代旧协议的魔法串 `$NoReturn`）。

错误 `kind`：`SyntaxError` / `BindError` / `EvalError` / `Timeout` / `AuthRequired` / `Internal`。

## UDP 发现

客户端向广播 `255.255.255.255:9978` **和**组播 `239.255.99.77:9978` 各发一次（公司网常禁其一），负载 `{"t":"feval2-discover","v":1}`。服务端 unicast 回到来源端点：

```json
{ "t":"feval2-announce", "v":1, "device":"…", "ip":"192.168.1.5", "port":9977, "app":"…", "platform":"Android" }
```

UDP 全禁时，CLI 提供显式 `feval2 discover --scan 192.168.1.0/24` 做 TCP 连接探测兜底。

## 认证

服务端配 `FevalServiceConfig.Token` 后，除 `ping` 外所有消息在 `auth` 成功前一律回 `AuthRequired`。明文传输，仅限可信局域网；无 TLS。

## 观察（watch）机制

`watch` 请求后，服务端每 `intervalMs` 复用 eval 处理器（因此在宿主主线程求值）对 `expr` 求值一次，推 `sample` 事件；`durationMs` 到时推最后一个 `final:true` 的 sample 并注销该 watch。客户端 `unwatch` 或连接断开也会终止。多个 watch/连接互不干扰。
