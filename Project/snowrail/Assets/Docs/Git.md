# Git 协作与纪律（Unity 版）

> 给不熟 Git 的组员。**照抄命令就行。**
> 我们用的是 **GitHub**（不是 Unity 自己的云）——因为工程本体很小（0.3MB），而你们大概率已经用过 GitHub；Unity 云那套要多学一个界面，不值得。

---

## 0 两个文件已经配好了，你什么都不用做

工程根目录已经有：
- **`.gitignore`** —— 保证 `Library/`（1.8GB 自动生成物）**永远不会被提交**
- **`.gitattributes`** —— 保证 Windows / Mac 之间换行符不会互相改乱

**你要做的事只有一件：别去动这两个文件。**

---

## 1 第一次拉工程（照做）

```powershell
git clone https://github.com/libiwolve/snowrail.git
cd snowrail/Project/snowrail
```

然后用 **Unity 2022.3.62f3c1** 打开这个目录（Unity Hub → Add → 选 `Project/snowrail`）。

**三件正常现象，别慌：**
1. **第一次打开很慢**（几分钟）—— Unity 在本地重建 `Library/`，**这个东西不跟着 Git 走**，你本地重新生成的就是对的。
2. Unity 提示"要升级工程版本" → **点不升级**。大家必须同一个版本。
3. 打开后 `Assets/` 里没有 `Library`，**这是正常的**。

---

## 2 每天三条命令（最常用的）

### 开工第一件事：拉最新

```powershell
git pull
```
> **不 pull 就开始干活 = 今晚必冲突。** 这一步不能省。

### 干完一段：提交

```powershell
git add .
git commit -m "T1: 六边形网格能铺出来了"
git push
```

**提交信息写清"哪个任务 + 干了什么"**，别写 "update" / "修改"。

### 收工：确认推上去了

```powershell
git push
git log --oneline -3
```
看到你那条 commit 在列表里，就说明推上去了。

---

## 3 ⭐ 三条纪律（比会用命令重要一万倍）

### 纪律一：一人一场景、一人一目录

Unity 最坑的是**场景冲突**（`.unity` 文件冲突基本合不动）。所以：

| 谁 | 只在哪个目录写代码 | 只用哪个场景 |
|---|---|---|
| T1 地图 | `Assets/Scripts/Map/` | `Assets/Scenes/Map_Dev_<你名字>.unity` |
| T2 列车 | `Assets/Scripts/Train/` | 自己一个 |
| … | … | … |

**规则：每个人的开发场景都自己新建一个，命名带上自己名字。**
这样你就算把场景改炸了，也只炸你自己的。

### 纪律二：不要两个人同时改同一个文件

要改别人目录里的东西 → **先在群里说**。
要改 `Assets/Scripts/Core/` → **必须先说**（那是 6 个人共用的地基，你改了别人可能直接编译不过）。

### 纪律三：`Core/` 只读

`Assets/Scripts/Core/` 是公共骨架。**加字段、加接口方法都要先在群里讲**，由我统一改完大家再拉。

---

## 4 冲突了怎么办

### 情况一：代码文件冲突（`.cs`）

Git 会在文件里插 `<<<<<<<` 标记。**看不懂就找人一起看**，别瞎删。
认怂的办法（放弃你本地的改动，用远端的）：
```powershell
git checkout -- 冲突的文件路径
git pull
```

### 情况二：场景 / 预制体冲突（`.unity` / `.prefab`）

**别尝试手工合。** 最省事的办法：
```powershell
git checkout -- Assets/Scenes/你的场景.unity
```
等于"放弃这个场景的改动，用仓库里的版本"，然后重新搭一遍。
**所以你才要一人一场景** —— 这样这事几乎不会发生。

---

## 5 千万不要做的五件事

1. ❌ **不要提交 `Library/`**（`.gitignore` 已经挡住了；但如果它出现在 `git status` 里，说明 `.gitignore` 被删了或改名了 —— 立刻在群里喊）
2. ❌ **不要删或改 `.gitignore` / `.gitattributes`**
3. ❌ **不要删 `.meta` 文件**（Unity 靠它认资源；删了资源就"消失"了）
4. ❌ **不要 `git push --force`**（会把别人的提交顶掉）
5. ❌ **不要在 Unity 开着的时候切分支**（切完容易乱；切之前先关 Unity）

---

## 6 现在这套够用吗？什么时候才需要 Git LFS

**现在完全够用**：工程本体只有 **0.3MB**（全是代码和小 YAML）。

**什么时候要上 LFS**：等美术资源进来、仓库明显变大（比如超过几百 MB）时。
那时最省事的做法是**只给美术目录上 LFS**：
```powershell
git lfs track "Assets/Art/**"
```
（`.gitattributes` 里已经留了位置和注释。）

**在那之前别碰 LFS** —— 它的免费额度很小（存储和月流量都是 GB 级），用错了比不用更麻烦。

---

## 7 一句话备忘

> **开工先 `git pull`，收工就 `git push`；一人一场景、一人一目录；`Core/` 改动先在群里说。**

有搞不定的，把 `git status` 的输出贴到群里，别自己硬试。
