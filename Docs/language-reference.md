# Feval2 语言参考

Feval2 是一个**解释执行的 C# 表达式/语句求值器**——不是编译器。它通过反射对运行中的对象求值，跟随真实 C# 语义。凡是不支持的构造，都会给出**带源码位置的明确错误**，绝不静默失败（这是对旧 Feval「静默丢弃」行为的根本修正）。

一次提交（submission）= 一段可含多条 `;` 分隔语句的文本；结果是最后一个有值语句的值。变量、`using`、`ans`（上次结果）在同一会话内跨提交持久。

---

## 支持能力总览

| 能力 | 支持 | 说明 |
|---|---|---|
| 表达式全集 | ✅ | 运算符全套、强转、is/as、typeof/nameof/default、new+初始化器、索引读写、插值字符串、元组 |
| 语句与控制流 | ✅ | if/else、for、foreach、while、块 `{}`、break/continue、`;` 多语句、块级作用域 |
| 泛型类型/方法/推断 | ✅ | 嵌套泛型实参 `Get<List<int>>()`、结构化推断 |
| Lambda / 委托 / LINQ 方法语法 | ✅ | 解释执行，绑定到目标委托类型；`list.Where(x => x.hp < 10).Select(x => x.name)` |
| 扩展方法 | ✅ | 按 using 命名空间可见性解析 |
| 完整反射 | ✅ | GetType/GetField/GetMethod/Invoke 全链路 |
| async/await | ⚠️ | 仅可调用现有 Task API（`.Result` / `.GetAwaiter().GetResult()` / `.Status`）；**不解释 `await`** |
| 元组 | ✅ | `(1, "a")`、`.Item1`（最多 8 元素） |
| 声明 class/interface/namespace | ❌ | 编译器职责 |
| LINQ 查询语法 `from…select` | ❌ | 语法糖，用方法语法 |
| record / dynamic / unsafe / 指针 | ❌ | — |

---

## 字面量

- **整数**：`42`、十六进制 `0x1F`、二进制 `0b101`、数字分隔符 `1_000`、后缀 `L`/`U`/`UL`。无后缀按大小依次取 `int`→`uint`→`long`→`ulong`。
- **实数**：`1.5` 默认 **double**（旧 Feval 曾默认 float，已修正）；后缀 `f`/`d`/`m`；科学计数 `1.5e-2`。
- **字符/字符串**：全套转义 `\n \t \" \\ \uXXXX`；逐字字符串 `@"c:\tmp"`；插值 `$"x={v}"`、`$"{v:F2}"`、`$"{v,10}"`，支持 `{{`/`}}` 转义与嵌套。
- `true` / `false` / `null`；全部类型关键字 `int bool string object …`。

## 运算符（C# 完整优先级）

算术 `+ - * / %`，比较 `== != < > <= >=`，逻辑 `&& || !`（短路），位运算 `& | ^ ~ << >>`，三元 `?:`，`??`，`?.` / `?[]`（整链空传播），C 风格强转 `(long)x`，`is` / `as` / `is T name`，一元 `+ - ! ~`，`++ --`（前后缀）。

关键语义（均已按真实 C# 修正）：
- `"a" + null` → `"a"`（null 当空串，不抛异常）
- 重载决策与实参传递按 C# 隐式数值加宽表：`longField.Equals(26124)` → true
- 成员查找合并 `Instance | Static`：实例链上可访问静态成员 `obj.StaticMember`
- `1 == 2` → false（旧 Feval 会静默返回 1）；`(1+2)*3` → 9（旧 Feval 无括号）

## 赋值与左值

`=` 及复合赋值 `+= -= *= /= %= &= |= ^= <<= >>= ??=`。合法左值：变量、成员链、**索引器**（`dict["k"] = v`、`arr[0] = v` 真正生效）。

**结构体写回链**：`transform.position.x = 5` 会把修改后的 `Vector3` 装箱值写回 `position` setter——旧 Feval 中这是静默无效操作。

## 语句与控制流

```csharp
var sum = 0;
for (var i = 1; i <= 100; i++) { sum += i; }
sum                                  // 5050

foreach (var e in enemies) { if (e.hp < 10) e.hp = 100; }

var weak = enemies.Where(e => e.hp < 10).ToList();
```

- 块 `{}` 有独立作用域；块内 `var` 不泄漏到外层，但可写外层变量。
- **迭代上限**（默认 10 万次/求值，可配）防止死循环卡死宿主主线程 → 超限报 `FE0404`。

## 泛型 / Lambda / LINQ

- 显式类型实参（含嵌套/数组）：`Foo<List<int>>()`、`Bar<int[]>()`。
- 结构化推断：`items.First()` 从 `IEnumerable<T>` 推出 T。
- Lambda 解释执行，绑定到目标委托类型（Func/Action/Predicate/Comparison，最多 3 参）。IL2CPP 下值类型泛型实参若缺 AOT 实例化，会给定向错误提示（加 AOTGenericReferences 或 HybridCLR 解释器程序集）。

## 内置命令

裸引用即调用：`vars`（列会话变量）、`usings`（列导入）、`help`。`` `expr ``（反引号）= 详细 dump。`#` 和 `//` 为行注释。

## 错误模型

每个错误带错误码 + `(行,列)` + caret 标记。错误码段：FE01xx 词法 / FE02xx 语法 / FE03xx 绑定 / FE04xx 运行时 / FE05xx 管线。绑定错误附候选签名 + did-you-mean + IL2CPP 裁剪提示。

```
(1,12): FE0304: 'System.String' has no member 'lenght' — did you mean Length?
"abc".lenght
           ^^^^^^
```

## 旧 Feval 缺陷对照（全部已修复）

回归测试见 `Tests/Editor/FevalFlawsRegression.cs`：`==` 比较、括号分组、`&&/||/!` 短路、`?:`/`??`/`?.`、C 强转、索引器赋值、实例链静态成员、`"a"+null`、数值加宽 Equals、方法名裸引用清晰报错、静默失败→定位报错、`1.5` 为 double、结构体写回、位运算/移位、枚举标志。
