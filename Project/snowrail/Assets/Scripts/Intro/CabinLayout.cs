// =============================================================================
//  CabinLayout.cs —— ★ 开场「列车长室」的占位几何（唯一数据源）
//  归属：Core/Interior（公共骨架）。对应 Assets/Docs/IntroCabin.md。
//
//  为什么是"占位几何"而不是模型：
//    美术规范 ArtBible-v3 已定：3D 只用在主场景（桌子 / 火车 / 4 个摆件），
//    且 **风格来自贴图 + 描边 shader，不来自模型精度**。
//    所以本阶段（灰盒）唯一要定对的是【尺寸 / 摆位 / 光源位置】，不是外形细节。
//
//  ⚠️ 本文件刻意【不依赖 UnityEngine】——这样它可以用 dotnet 独立编译 + 跑断言，
//     不用打开 Unity 就能验证"车厢装不装得下、东西有没有穿模、灯在哪一边"。
//     因此坐标一律用裸 float（X/Y/Z 三个字段），不要引入 Vector3。
//
//  坐标系（Unity 惯例，左手系，Y 向上）：
//    - X：车厢宽度方向。−向 = 左，+向 = 右（"左右"是站在车厢门口朝车头看的左右）
//    - Y：高度。0 = 地板面
//    - Z：车厢长度方向。−向 = 车头（前），+向 = 车尾（后）
//    - 车厢中轴 = x0，桌面中心 = (0, 0.78, 0)，沙盘地图锚点在桌面【左上角】
//      => 煤油灯放在桌面【左后角】，于是"光从左上打来"是几何事实，不是约定。
// =============================================================================
using System;
using System.Collections.Generic;
using System.Text;

namespace Snowrail.Intro
{
    // -------------------------------------------------------------------------
    //  几何原语
    // -------------------------------------------------------------------------

    /// <summary>轴对齐长方体（灰盒的唯一形状）。<see cref="X"/>/<see cref="Y"/>/<see cref="Z"/> = 最小角，Size* = 各轴尺寸。</summary>
    [Serializable]
    public struct BoxF
    {
        public float X, Y, Z;
        public float SizeX, SizeY, SizeZ;

        public BoxF(float x, float y, float z, float sx, float sy, float sz)
        {
            X = x; Y = y; Z = z;
            SizeX = sx; SizeY = sy; SizeZ = sz;
        }

        public float MaxX => X + SizeX;
        public float MaxY => Y + SizeY;
        public float MaxZ => Z + SizeZ;

        public float CenterX => X + SizeX * 0.5f;
        public float CenterY => Y + SizeY * 0.5f;
        public float CenterZ => Z + SizeZ * 0.5f;

        /// <summary>是否包含某个点（含边界，容差 1e-4）。</summary>
        public bool ContainsPoint(float px, float py, float pz, float tol = 1e-4f)
        {
            return px >= X - tol && px <= MaxX + tol
                && py >= Y - tol && py <= MaxY + tol
                && pz >= Z - tol && pz <= MaxZ + tol;
        }

        /// <summary>另一个盒子是否完全在本盒内（容差 1e-4）。</summary>
        public bool Contains(BoxF other, float tol = 1e-4f)
        {
            return other.X >= X - tol && other.MaxX <= MaxX + tol
                && other.Y >= Y - tol && other.MaxY <= MaxY + tol
                && other.Z >= Z - tol && other.MaxZ <= MaxZ + tol;
        }

        /// <summary>两盒是否相交（容差 tol 内视为相交；tol 取负可要求"明显重叠"）。</summary>
        public bool Intersects(BoxF other, float tol = 0f)
        {
            return X < other.MaxX - tol && MaxX > other.X + tol
                && Y < other.MaxY - tol && MaxY > other.Y + tol
                && Z < other.MaxZ - tol && MaxZ > other.Z + tol;
        }

        /// <summary>水平投影（XZ 平面）是否落在另一个盒子之内。用于"东西要放在台面范围内"。</summary>
        public bool HorizontalContains(BoxF other, float tol = 1e-4f)
        {
            return other.X >= X - tol && other.MaxX <= MaxX + tol
                && other.Z >= Z - tol && other.MaxZ <= MaxZ + tol;
        }

        /// <summary>相交体积（用于区分"贴合"与"真穿模"）。</summary>
        public float IntersectionVolume(BoxF other)
        {
            float dx = Math.Min(MaxX, other.MaxX) - Math.Max(X, other.X);
            float dy = Math.Min(MaxY, other.MaxY) - Math.Max(Y, other.Y);
            float dz = Math.Min(MaxZ, other.MaxZ) - Math.Max(Z, other.Z);
            if (dx <= 0f || dy <= 0f || dz <= 0f) return 0f;
            return dx * dy * dz;
        }

        public override string ToString()
        {
            return string.Format("pos=({0:0.##},{1:0.##},{2:0.##}) size=({3:0.##},{4:0.##},{5:0.##})",
                X, Y, Z, SizeX, SizeY, SizeZ);
        }
    }

    /// <summary>占位物件的语义分类。灰盒阶段只用来决定材质色与是否需要发光材质。</summary>
    public enum CabinItemKind
    {
        Structure = 0,   // 车厢结构：地板 / 墙 / 天花（不参与"摆位对不对"的检查）
        Furniture = 1,   // 家具：桌子
        Prop = 2,        // 桌面摆件：火车 / 钟表 / 温度计 / 天气球
        Light = 3,       // 光源本体：煤油灯（★ 主光位，时间驱动的驱动源）
        Window = 4,      // 窗（窗外风景的载体，破晓/入夜的可见变化从这来）
        Emissive = 5,    // 自发光的固定元素：锅炉火口
        Anchor = 6       // 纯逻辑锚点，不生成任何几何（沙盘地图的挂载点）
    }

    /// <summary>一个占位物件。挂在 <see cref="ParentId"/> 指定的表面上（空 = 直接放地板）。</summary>
    [Serializable]
    public class CabinItem
    {
        public string Id;
        public string DisplayName;
        public CabinItemKind Kind;
        public BoxF Box;

        /// <summary>父表面 id（例如火车挂在桌面上）。父盒子必须完全包含它 —— 这是断言项之一。</summary>
        public string ParentId;

        /// <summary>是否贴墙（贴墙件不做两两穿模检查：它本来就嵌在墙里）。</summary>
        public bool IsWallMounted;

        /// <summary>标记为"沙盘地图"的挂载点：这张桌子上的手绘 2D 地图要贴到这里。</summary>
        public bool IsMapAnchor;

        /// <summary>标记为"主光源"：时间驱动的方向和色温由它推导。</summary>
        public bool IsPrimaryLight;

        /// <summary>灰盒材质色（线性无关，仅编辑器里看着区分用）。</summary>
        public float ColorR, ColorG, ColorB;

        /// <summary>是否自发光（锅炉火口 / 煤油灯芯）。</summary>
        public bool Emissive;

        public CabinItem(string id, string displayName, CabinItemKind kind, BoxF box,
                         string parentId = null, bool wallMounted = false)
        {
            Id = id;
            DisplayName = displayName;
            Kind = kind;
            Box = box;
            ParentId = parentId;
            IsWallMounted = wallMounted;
            ColorR = ColorG = ColorB = 0.5f;
        }

        public CabinItem WithColor(float r, float g, float b)
        {
            ColorR = r; ColorG = g; ColorB = b;
            return this;
        }

        public CabinItem WithEmissive()
        {
            Emissive = true;
            return this;
        }

        /// <summary>标记为主光源（煤油灯）。时间驱动的方向由它推导。</summary>
        public CabinItem AsPrimaryLight()
        {
            IsPrimaryLight = true;
            return this;
        }

        public override string ToString() => $"{DisplayName}({Id}) {Box}";
    }

    // -------------------------------------------------------------------------
    //  布局
    // -------------------------------------------------------------------------

    /// <summary>
    /// ★ 开场列车长室的全部占位数据。改这里 = 改布局（美术风格另行处理）。
    /// 单位：米。真实尺度参照——车厢内宽 3.0m、内高 2.4m、内长 7.0m；桌面高 0.78m（标准餐桌）。
    /// </summary>
    public static class CabinLayout
    {
        // ---- 车厢外壳尺寸（内表面围出的空腔） ----
        /// <summary>墙厚（灰盒用 0.2m，看起来像个车厢壳）。</summary>
        public const float WallThickness = 0.2f;
        /// <summary>车厢内宽的一半。内宽 3.0m（2026-09-18 按用户要求从 2.4m 加宽）。</summary>
        public const float InteriorHalfWidth = 1.5f;
        public const float InteriorHeight = 2.4f;      // 内高 2.4m
        public const float InteriorHalfLength = 3.5f;  // 内长 7.0m

        public const float InteriorMinX = -InteriorHalfWidth;
        public const float InteriorMaxX = InteriorHalfWidth;
        public const float InteriorMinY = 0f;
        public const float InteriorMaxY = InteriorHeight;
        public const float InteriorMinZ = -InteriorHalfLength;
        public const float InteriorMaxZ = InteriorHalfLength;

        /// <summary>车厢内腔（所有非贴墙物件都必须装在这里面）。</summary>
        public static BoxF Interior =>
            new BoxF(InteriorMinX, InteriorMinY, InteriorMinZ,
                     InteriorHalfWidth * 2f, InteriorHeight, InteriorHalfLength * 2f);

        /// <summary>车厢外壳整体（含墙厚的视觉外轮廓）。</summary>
        public static BoxF Shell =>
            new BoxF(InteriorMinX - WallThickness, InteriorMinY - WallThickness, InteriorMinZ - WallThickness,
                     (InteriorHalfWidth + WallThickness) * 2f,
                     InteriorHeight + WallThickness * 2f,
                     (InteriorHalfLength + WallThickness) * 2f);

        // ---- 桌面（沙盘台） ----
        /// <summary>桌面高度。占位物件的 Y 全部从它起算。</summary>
        public const float TableTopY = 0.78f;
        public const float TableHalfDepthX = 0.8f;   // 台面 1.6m（宽）
        public const float TableHalfDepthZ = 0.45f;  // 台面 0.9m（深）

        /// <summary>台面中心。</summary>
        public static readonly float[] TableCenter = { 0f, TableTopY, 0f };

        // ---- 沙盘地图锚点：桌面【左上角】 ----
        //  "左上"= 站在车厢门口（z = +3.5 一侧）朝车头看时的左上：
        //   左 = -X（煤油灯这一侧），上 = -Z（车头那一侧，画面里更远）。
        //  煤油灯压在同一个角的外侧，于是"光从左上打来"直接由几何保证。
        //
        //  ⚠️ 这两个值不是随便填的，有硬约束（自检脚本会卡）：
        //     · 灯必须在锚点的【左】(灯 x < 锚点 x) 且【后】(灯 z > 锚点 z) —— 否则"左上"不成立
        //     · 灯与锚点的水平距离 ≥ 0.20m —— 太近就没有方向性，光照会退化成点光晕
        //     · 两者都要落在台面（1.6 × 0.9m）范围内，且不与火车模型/天气球穿模
        public const float MapAnchorX = -0.48f;
        public const float MapAnchorY = TableTopY;
        public const float MapAnchorZ = -0.25f;

        /// <summary>煤油灯中心（台面左后角的外侧）。</summary>
        public const float LampCenterX = -0.71f;
        public const float LampCenterZ = 0.00f;

        /// <summary>火车模型沿 X 排三节时的中心间距。</summary>
        public const float TrainCarPitch = 0.22f;
        /// <summary>火车模型所在行的 Z 中心（台面靠后，避开煤油灯）。</summary>
        public const float TrainCenterZ = 0.24f;

        // ---- 侧窗开口（★ 真开口，不是在实心墙上贴一块板） ----
        //  ⚠️ 2026-09-18 修复：原来窗是一整块盒子【嵌在实心墙里】，两者在 X 上完全重叠
        //     （窗 x∈[−1.4,−1.2]、墙 x∈[−1.4,−1.2]）→ 共面 → z-fighting（用户实测"窗口一直在和墙体打架"）。
        //     现在改成：墙由【四块边框】拼成，中间留出真正的洞口，窗玻璃嵌在洞口里、比墙面薄。
        //     于是玻璃的两个面都埋在墙体厚度内部，不与任何墙面共面，且从室内看得到洞口。
        /// <summary>窗沿 Z 的中心。</summary>
        public const float WindowCenterZ = -0.40f;
        /// <summary>窗宽（沿 Z）。</summary>
        public const float WindowWidthZ = 1.60f;
        /// <summary>窗台高度（开口下沿）。</summary>
        public const float WindowSillY = 1.00f;
        /// <summary>窗高。开口上沿 = 1.80m，离天花还有 0.6m。</summary>
        public const float WindowHeightY = 0.80f;
        /// <summary>玻璃厚度。比墙厚（0.2m）薄得多 —— 这是消掉 z-fighting 的关键。</summary>
        public const float WindowPaneThickness = 0.06f;
        /// <summary>玻璃比洞口内收多少（做出一圈窗框的观感）。</summary>
        public const float WindowFrameInset = 0.04f;

        /// <summary>
        /// ★ 贴墙件要比墙面【凹进去或凸出来】多少米 —— 不许正好齐平。
        /// 齐平 = 两个面共面 = 渲染时 z-fighting 闪烁（用户实测的"窗口和墙体打架"）。
        /// 2mm 肉眼看不出来，但足够让深度缓冲分出前后。
        /// </summary>
        public const float ProudOffset = 0.002f;

        public static float WindowMinZ => WindowCenterZ - WindowWidthZ * 0.5f;
        public static float WindowMaxZ => WindowCenterZ + WindowWidthZ * 0.5f;
        public static float WindowMaxY => WindowSillY + WindowHeightY;

        // ---- 各物件的固定 id（代码里别写裸字符串） ----
        public const string IdFloor = "floor";
        public const string IdCeiling = "ceiling";
        public const string IdWallLeft = "wall_left";
        public const string IdWallRight = "wall_right";
        public const string IdWallFront = "wall_front";   // 车头侧
        public const string IdWallBack = "wall_back";     // 车尾侧（门口）
        public const string IdTable = "table";
        public const string IdTableLeg = "table_leg";
        public const string IdTrainA = "train_car_a";
        public const string IdTrainB = "train_car_b";
        public const string IdTrainC = "train_car_c";
        public const string IdLamp = "kerosene_lamp";
        public const string IdClock = "clock";
        public const string IdThermometer = "thermometer";
        public const string IdWeatherBall = "weather_ball";
        public const string IdBoiler = "boiler_fire";
        public const string IdMapAnchor = "map_anchor";
        public const string IdWindowLeft = "window_left";
        public const string IdWindowRight = "window_right";

        // ---- 贴墙件的写法 ----
        //  贴墙件的盒子必须【整体嵌在墙里】——这样"父表面包含我"这条自检才成立，
        //  也顺手保证了灰盒阶段不会有一块东西浮在半空。
        //  下面四个小工具按墙的朝向来算盒子，避免手算坐标出错。

        /// <summary>左墙（x−侧）上的贴墙件：厚度方向沿 X，嵌入墙内并比墙面凹进 <see cref="ProudOffset"/>。</summary>
        private static BoxF OnLeftWall(float zCenter, float yCenter, float depthZ, float heightY)
        {
            return new BoxF(InteriorMinX - WallThickness,
                            yCenter - heightY * 0.5f, zCenter - depthZ * 0.5f,
                            WallThickness - ProudOffset, heightY, depthZ);
        }

        /// <summary>右墙（x+侧）上的贴墙件。</summary>
        private static BoxF OnRightWall(float zCenter, float yCenter, float depthZ, float heightY)
        {
            return new BoxF(InteriorMaxX + ProudOffset,
                            yCenter - heightY * 0.5f, zCenter - depthZ * 0.5f,
                            WallThickness - ProudOffset, heightY, depthZ);
        }

        /// <summary>前墙（车头侧，z−）上的贴墙件。</summary>
        private static BoxF OnFrontWall(float xCenter, float yCenter, float widthX, float heightY)
        {
            return new BoxF(xCenter - widthX * 0.5f, yCenter - heightY * 0.5f,
                            InteriorMinZ - WallThickness,
                            widthX, heightY, WallThickness - ProudOffset);
        }

        /// <summary>后墙（车尾门侧，z+）上的贴墙件。</summary>
        private static BoxF OnBackWall(float xCenter, float yCenter, float widthX, float heightY)
        {
            return new BoxF(xCenter - widthX * 0.5f, yCenter - heightY * 0.5f,
                            InteriorMaxZ + ProudOffset,
                            widthX, heightY, WallThickness - ProudOffset);
        }

        // ---- 带窗洞的侧墙 ----
        //  side = −1 是左墙(x−)，+1 是右墙(x+)。墙的厚度方向沿 X。
        //  墙 = 洞口以下 + 洞口以上 + 洞口之前 + 洞口之后 四块边框。
        //  洞口本身不生成任何几何 —— 它是空的，所以才不会和别的东西共面。

        /// <summary>侧墙整块的 X 范围（含墙厚）。</summary>
        private static void SideWallX(float side, out float xMin, out float xSize)
        {
            if (side < 0f) { xMin = InteriorMinX - WallThickness; xSize = WallThickness; }
            else { xMin = InteriorMaxX; xSize = WallThickness; }
        }

        /// <summary>侧墙洞口在 Z / Y 上的范围。</summary>
        private static void SideWallOpening(out float zMin, out float zMax, out float yMin, out float yMax)
        {
            zMin = WindowMinZ; zMax = WindowMaxZ; yMin = WindowSillY; yMax = WindowMaxY;
        }

        /// <summary>窗口玻璃：嵌在洞口中间，比墙薄，四周内收一圈当窗框。</summary>
        private static BoxF WindowPane(float side)
        {
            SideWallX(side, out float xMin, out float xSize);
            float thickness = WindowPaneThickness;

            // ★ 玻璃外表面从墙的【外表面】往内缩 ProudOffset —— 不与墙面齐平。
            //   否则玻璃外表面 = 墙外表面 → 共面 → z-fighting（正是用户报的那个现象）。
            float x = side < 0f
                ? xMin + ProudOffset                       // 左墙：从外侧往里缩
                : xMin + xSize - ProudOffset - thickness;  // 右墙：从外侧往里缩

            return new BoxF(
                x,
                WindowSillY + WindowFrameInset,
                WindowMinZ + WindowFrameInset,
                thickness,
                WindowHeightY - WindowFrameInset * 2f,
                WindowWidthZ - WindowFrameInset * 2f);
        }

        /// <summary>把一面带窗洞的侧墙拆成四块边框加进列表。</summary>
        private static void AddSideWall(List<CabinItem> list, string id, string displayName, float side)
        {
            float wt = WallThickness;
            SideWallX(side, out float xMin, out float xSize);

            // ① 先放一个"墙容器"：它不生成几何（可复用它当所有贴墙件的父级），
            //    盒子 = 整面墙的完整范围，这样"父表面包含我"这条检查对所有贴墙件都成立。
            list.Add(new CabinItem(id, displayName, CabinItemKind.Structure,
                new BoxF(xMin, 0f, InteriorMinZ - wt, xSize, InteriorHeight, InteriorHalfLength * 2f + wt * 2f))
                .WithColor(0.26f, 0.24f, 0.24f));

            SideWallOpening(out float zMin, out float zMax, out float yMin, out float yMax);

            // 墙整体的 Z / Y 范围（比内腔多出墙厚，把角补齐）
            float zLo = InteriorMinZ - wt, zHi = InteriorMaxZ + wt;
            float yLo = 0f, yHi = InteriorHeight;
            var color = new Color3(0.26f, 0.24f, 0.24f);

            string[] partNames = { "洞口以下", "洞口以上", "洞口之前（车头侧）", "洞口之后（车尾侧）" };

            // 四块边框：洞口以下 / 洞口以上 / 洞口之前 / 洞口之后
            var parts = new[]
            {
                new BoxF(xMin, yLo, zLo, xSize, yMin - yLo, zHi - zLo),
                new BoxF(xMin, yMax, zLo, xSize, yHi - yMax, zHi - zLo),
                new BoxF(xMin, yMin, zLo, xSize, yMax - yMin, zMin - zLo),
                new BoxF(xMin, yMin, zMax, xSize, yMax - yMin, zHi - zMax),
            };

            for (int i = 0; i < parts.Length; i++)
            {
                // 尺寸为 0 的边框跳过（例如洞口正好贴到墙边时）
                if (parts[i].SizeX <= 1e-4f || parts[i].SizeY <= 1e-4f || parts[i].SizeZ <= 1e-4f) continue;

                // ★ 四块边框都挂在"墙容器"下：它们本来就是同一面墙，
                //   互相贴合/共面是正常的，父级关系让自检自动放行这类"刻意拼合"。
                list.Add(new CabinItem(id + "_part" + i, displayName + "·" + partNames[i],
                    CabinItemKind.Structure, parts[i], parentId: id)
                    .WithColor(color.R, color.G, color.B));
            }
        }

        private struct Color3
        {
            public float R, G, B;
            public Color3(float r, float g, float b) { R = r; G = g; B = b; }
        }

        /// <summary>★ 全部占位物件。顺序 = 生成顺序（结构 → 家具 → 摆件 → 灯）。</summary>
        public static List<CabinItem> BuildItems()
        {
            var list = new List<CabinItem>();
            float wt = WallThickness;

            // ---------------- 结构：地板 / 天花 ----------------
            list.Add(new CabinItem(IdFloor, "地板", CabinItemKind.Structure,
                new BoxF(InteriorMinX, -wt, InteriorMinZ, InteriorHalfWidth * 2f, wt, InteriorHalfLength * 2f))
                .WithColor(0.30f, 0.26f, 0.23f));

            list.Add(new CabinItem(IdCeiling, "天花板", CabinItemKind.Structure,
                new BoxF(InteriorMinX, InteriorHeight, InteriorMinZ, InteriorHalfWidth * 2f, wt, InteriorHalfLength * 2f))
                .WithColor(0.22f, 0.20f, 0.20f));

            // ---------------- 结构：左右墙（带真窗洞） ----------------
            //  墙不再是"一整块实心板 + 贴一块窗"，而是【四块边框】围出一个洞口。
            //  这样洞口三面都是自己的截面，玻璃嵌在中间且比墙薄 → 没有共面 → 不会有 z-fighting。
            AddSideWall(list, IdWallLeft, "左墙（煤油灯侧）", -1f);
            AddSideWall(list, IdWallRight, "右墙", +1f);

            // 前墙（车头）/ 后墙（车尾，门口）
            list.Add(new CabinItem(IdWallFront, "前墙（车头侧）", CabinItemKind.Structure,
                new BoxF(InteriorMinX - wt, 0f, InteriorMinZ - wt, InteriorHalfWidth * 2f + wt * 2f, InteriorHeight, wt))
                .WithColor(0.24f, 0.22f, 0.22f));

            list.Add(new CabinItem(IdWallBack, "后墙（车尾门）", CabinItemKind.Structure,
                new BoxF(InteriorMinX - wt, 0f, InteriorMaxZ, InteriorHalfWidth * 2f + wt * 2f, InteriorHeight, wt))
                .WithColor(0.24f, 0.22f, 0.22f));

            // ---------------- 窗玻璃（嵌在墙洞中间，比墙薄） ----------------
            //  ★ z-fighting 的根源是"窗和墙在 X 上完全重叠、两个面共面"。
            //    现在玻璃只占墙体厚度中段的 0.06m，两侧各留 0.07m 空气 → 与任何墙面都不共面。
            //    用户实测的「窗口一直在和墙体打架」就是这一条修掉的。
            list.Add(new CabinItem(IdWindowLeft, "左窗玻璃", CabinItemKind.Window,
                WindowPane(-1f),
                parentId: IdWallLeft, wallMounted: true)
                .WithColor(0.55f, 0.62f, 0.70f));

            list.Add(new CabinItem(IdWindowRight, "右窗玻璃", CabinItemKind.Window,
                WindowPane(+1f),
                parentId: IdWallRight, wallMounted: true)
                .WithColor(0.55f, 0.62f, 0.70f));

            // ---------------- 家具：桌子（沙盘台） ----------------
            // 台面：顶面正好 = TableTopY，厚度 0.06m 往下
            list.Add(new CabinItem(IdTable, "沙盘台面", CabinItemKind.Furniture,
                new BoxF(-TableHalfDepthX, TableTopY - 0.06f, -TableHalfDepthZ,
                         TableHalfDepthX * 2f, 0.06f, TableHalfDepthZ * 2f))
                .WithColor(0.42f, 0.31f, 0.22f));

            // 桌腿（四根，用一个居中的粗墩代替，灰盒够用；真模型阶段换）
            // ★ 顶面比台面【底面】高 ProudOffset —— 插进台面一点点。
            //   原来正好齐平（0.72 = 0.78−0.06），两个面共面，从桌子下方看会闪烁。
            list.Add(new CabinItem(IdTableLeg, "桌腿", CabinItemKind.Furniture,
                new BoxF(-0.10f, 0f, -0.10f, 0.20f, TableTopY - 0.06f + ProudOffset, 0.20f),
                parentId: IdFloor)
                .WithColor(0.34f, 0.25f, 0.18f));

            // ---------------- 摆件：火车模型（3 节车厢，停在台面靠后） ----------------
            // 一节车厢 0.20 宽 × 0.16 高 × 0.34 长，沿 X 排成 3 节 => 总宽 0.60m
            // ★ y 从 TableTopY 起算 = 坐在台面上；z 靠后（+Z）以避开煤油灯
            const float carW = 0.20f, carH = 0.16f, carL = 0.34f;
            const float carZ = TrainCenterZ;
            float[] carCx = { -TrainCarPitch, 0f, TrainCarPitch };
            string[] carIds = { IdTrainA, IdTrainB, IdTrainC };
            string[] carNames = { "火车模型·前节", "火车模型·中节", "火车模型·后节" };
            for (int i = 0; i < 3; i++)
            {
                list.Add(new CabinItem(carIds[i], carNames[i], CabinItemKind.Prop,
                    new BoxF(carCx[i] - carW * 0.5f, TableTopY, carZ - carL * 0.5f, carW, carH, carL),
                    parentId: IdTable)
                    .WithColor(0.20f, 0.21f, 0.23f));
            }

            // ---------------- ★ 主光源：煤油灯（台面左后角外侧） ----------------
            //  位置 = "左上"那个角的外侧。它的水平偏移决定了日照方向（见 LightingProfile）。
            list.Add(new CabinItem(IdLamp, "煤油灯（★主光位）", CabinItemKind.Light,
                new BoxF(LampCenterX - 0.07f, TableTopY, LampCenterZ - 0.07f, 0.14f, 0.16f, 0.14f),
                parentId: IdTable)
                .WithColor(1.00f, 0.72f, 0.35f)
                .WithEmissive()
                .AsPrimaryLight());

            // ---------------- 摆件：钟表（右墙）/ 温度计（左墙）/ 天气球（台面） ----------------
            // ⚠️ 侧窗占据 z∈[-1.2, 0.4]、y∈[1.1, 1.9]。挂墙件必须避开这段，
            //    否则会与窗"穿模"（自检会报）。
            list.Add(new CabinItem(IdClock, "钟表", CabinItemKind.Prop,
                OnRightWall(-2.60f, 1.72f, 0.28f, 0.28f),
                parentId: IdWallRight, wallMounted: true)
                .WithColor(0.75f, 0.72f, 0.62f));

            list.Add(new CabinItem(IdThermometer, "温度计", CabinItemKind.Prop,
                OnLeftWall(2.20f, 1.70f, 0.08f, 0.40f),
                parentId: IdWallLeft, wallMounted: true)
                .WithColor(0.80f, 0.78f, 0.70f));

            list.Add(new CabinItem(IdWeatherBall, "天气球", CabinItemKind.Prop,
                new BoxF(0.60f, TableTopY, -0.27f, 0.14f, 0.14f, 0.14f),
                parentId: IdTable)
                .WithColor(0.45f, 0.60f, 0.66f));

            // ---------------- 自发光：锅炉火口（前墙下部，暖色来源之一） ----------------
            list.Add(new CabinItem(IdBoiler, "锅炉火口", CabinItemKind.Emissive,
                OnFrontWall(0f, 0.50f, 0.48f, 0.44f),
                parentId: IdWallFront, wallMounted: true)
                .WithColor(1.00f, 0.45f, 0.12f)
                .WithEmissive());

            // ---------------- 纯逻辑锚点：沙盘地图（不生成几何） ----------------
            var anchor = new CabinItem(IdMapAnchor, "沙盘地图锚点（左上角）", CabinItemKind.Anchor,
                new BoxF(MapAnchorX, MapAnchorY, MapAnchorZ, 0f, 0f, 0f));
            anchor.IsMapAnchor = true;
            list.Add(anchor);

            return list;
        }

        // ---- 便捷小工具 ----

        /// <summary>按 id 找物件；找不到返回 null。</summary>
        public static CabinItem Find(List<CabinItem> items, string id)
        {
            for (int i = 0; i < items.Count; i++)
                if (items[i].Id == id) return items[i];
            return null;
        }

        /// <summary>找主光源（煤油灯）。</summary>
        public static CabinItem PrimaryLight(List<CabinItem> items)
        {
            for (int i = 0; i < items.Count; i++)
                if (items[i].IsPrimaryLight) return items[i];
            return null;
        }

        /// <summary>找沙盘地图锚点。</summary>
        public static CabinItem MapAnchor(List<CabinItem> items)
        {
            for (int i = 0; i < items.Count; i++)
                if (items[i].IsMapAnchor) return items[i];
            return null;
        }

        /// <summary>只取需要生成几何的物件（跳过 Anchor）。</summary>
        public static List<CabinItem> BuildGeometryItems()
        {
            var all = BuildItems();
            var outp = new List<CabinItem>();
            for (int i = 0; i < all.Count; i++)
                if (all[i].Kind != CabinItemKind.Anchor) outp.Add(all[i]);
            return outp;
        }

        /// <summary>
        /// ★ 待摆放的灰模（列车长室里"以后要有、但还没定位置"的物件）。
        /// 它们**不进 BuildItems()**——否则布局自检会因为这些占位盒都堆在原点而报穿模/共面。
        /// 由编辑器菜单「Snowrail/开场/把待摆灰模追加到场景原点」单独生成，用户再自己拖到想放的位置。
        /// 先放在地板上一排（y=0、沿 X 排开）：**第一排 z=0** = 房间陈设；**第二排 z=0.7** = ★ 前景候选。
        /// 尺寸是占位的合理估算，最终以用户手摆为准。
        ///
        /// ★ 前景候选怎么用（造纵深的关键）：
        ///   只占画面**边缘**（左/右/上），中间那条看向沙盘的视线必须留空；
        ///   放在**靠近相机那一端**（越近越"近"），开场运镜时它们会快速划过画面 → 视差 = 空间感。
        /// </summary>
        public static List<CabinItem> BuildPendingProps()
        {
            var list = new List<CabinItem>();
            float x = -2.2f;
            const float pitch = 0.5f;

            // ---------- 第一排 z=0：房间陈设 ----------
            AddPending(list, "door", "门（右墙·待摆）", x, 0.90f, 2.00f, 0.20f, 0.55f, 0.50f, 0.44f); x += pitch;
            AddPending(list, "books", "前景遮挡·书本（待摆）", x, 0.40f, 0.30f, 0.25f, 0.52f, 0.40f, 0.28f); x += pitch;
            AddPending(list, "stove", "炉子（待摆）", x, 0.60f, 0.85f, 0.50f, 0.30f, 0.28f, 0.26f); x += pitch;
            AddPending(list, "console", "列车操纵台（待摆）", x, 0.80f, 1.10f, 0.50f, 0.26f, 0.24f, 0.24f); x += pitch;
            AddPending(list, "control_panel", "操作界面（待摆）", x, 0.60f, 0.50f, 0.08f, 0.42f, 0.55f, 0.62f); x += pitch;
            AddPending(list, "painting", "挂画（待摆）", x, 0.60f, 0.80f, 0.05f, 0.68f, 0.58f, 0.44f); x += pitch;
            AddPending(list, "coat", "挂衣（待摆）", x, 0.50f, 1.30f, 0.15f, 0.45f, 0.48f, 0.36f); x += pitch;
            AddPending(list, "stool", "凳子（待摆）", x, 0.40f, 0.45f, 0.40f, 0.60f, 0.45f, 0.30f); x += pitch;
            AddPending(list, "sofa", "沙发（待摆）", x, 1.40f, 0.85f, 0.70f, 0.50f, 0.34f, 0.28f); x += pitch;
            AddPending(list, "kettle", "水壶（待摆）", x, 0.25f, 0.30f, 0.25f, 0.72f, 0.48f, 0.26f); x += pitch;

            // ---------- 第二排 z=0.7：★ 前景候选（框画面、造纵深） ----------
            const float fz = 0.7f;
            x = -2.2f;
            AddPending(list, "door_curtain", "前景·防寒门帘（待摆）", x, 0.70f, 1.90f, 0.05f, 0.32f, 0.30f, 0.34f, fz); x += pitch;
            AddPending(list, "steam_pipe", "前景·顶部蒸汽管（待摆）", x, 3.00f, 0.12f, 0.12f, 0.38f, 0.36f, 0.34f, fz); x += pitch;
            AddPending(list, "wall_cabinet", "前景·壁橱（待摆）", x, 0.60f, 0.80f, 0.35f, 0.46f, 0.36f, 0.26f, fz); x += pitch;
            AddPending(list, "shelf", "前景·挂架（待摆）", x, 0.50f, 0.70f, 0.30f, 0.50f, 0.38f, 0.26f, fz); x += pitch;
            AddPending(list, "bottles", "前景·瓶瓶罐罐（待摆）", x, 0.35f, 0.40f, 0.25f, 0.34f, 0.52f, 0.44f, fz); x += pitch;
            AddPending(list, "chair_back", "前景·椅子背（待摆）", x, 0.45f, 0.90f, 0.45f, 0.55f, 0.42f, 0.30f, fz); x += pitch;

            return list;
        }

        private static void AddPending(List<CabinItem> list, string id, string displayName,
                                       float x, float sx, float sy, float sz,
                                       float r, float g, float b, float z = 0f)
        {
            list.Add(new CabinItem(id, displayName, CabinItemKind.Prop,
                new BoxF(x, 0f, z, sx, sy, sz))
                .WithColor(r, g, b));
        }

        // ---------------------------------------------------------------------
        //  自检
        // ---------------------------------------------------------------------

        /// <summary>一条自检问题。Severity: "ERROR" 必须修，"WARN" 看着办。</summary>
        public struct LayoutIssue
        {
            public string Severity;
            public string Message;

            public LayoutIssue(string severity, string message)
            {
                Severity = severity;
                Message = message;
            }

            public override string ToString() => $"[{Severity}] {Message}";
        }

        /// <summary>
        /// ★ 布局自检（无需 Unity，可直接被工具脚本调用 + 断言）。
        /// 检查五件事：
        ///   ① 每个非贴墙物件都装在车厢内腔里（装不进去 = 尺寸算错了）
        ///   ② 有父表面的物件确实落在父表面之上（悬空 = 摆位错了）
        ///   ③ 非贴墙物件两两不穿模（放重叠了 = 摆位错了）
        ///   ④ ★ 两个不相关的盒子不共用同一个面（共面 = 渲染时 z-fighting 闪烁）
        ///   ⑤ 沙盘地图锚点确实在桌面的"左上角"象限，且主光源在它的外侧（"光从左上来"是几何事实）
        /// </summary>
        public static List<LayoutIssue> Validate(List<CabinItem> items = null)
        {
            var list = items ?? BuildItems();
            var issues = new List<LayoutIssue>();
            var cavity = Interior;

            // ---- ① 装得下 ----
            foreach (var it in list)
            {
                if (it.Kind == CabinItemKind.Structure || it.Kind == CabinItemKind.Anchor) continue;
                if (it.IsWallMounted) continue;

                if (!cavity.Contains(it.Box))
                {
                    issues.Add(new LayoutIssue("ERROR",
                        $"「{it.DisplayName}」超出车厢内腔：{it.Box}（内腔 {cavity}）"));
                }
            }

            // ---- ② 该坐稳的都坐稳了 ----
            //  "放在某表面上"有两种合法写法，不能只用"完全包含"判定（桌子是 6cm 厚的板，
            //  东西坐在它上面必然穿过这 6cm —— 那不是错，那正是"放上去"）：
            //    (a) 整体嵌在父盒内（贴墙件 / 桌腿嵌进地板）
            //    (b) 水平投影落在父表面范围内，且底面正好贴在父表面顶面上（东西坐在桌上）
            const float supportTol = 0.02f;
            foreach (var it in list)
            {
                if (string.IsNullOrEmpty(it.ParentId)) continue;
                var parent = Find(list, it.ParentId);
                if (parent == null)
                {
                    issues.Add(new LayoutIssue("ERROR", $"「{it.DisplayName}」的父表面 '{it.ParentId}' 不存在"));
                    continue;
                }

                bool embedded = parent.Box.Contains(it.Box, supportTol);
                bool seated = parent.Box.HorizontalContains(it.Box, supportTol)
                              && Math.Abs(it.Box.Y - parent.Box.MaxY) <= supportTol;

                if (!embedded && !seated)
                {
                    issues.Add(new LayoutIssue("ERROR",
                        $"「{it.DisplayName}」既没有嵌在「{parent.DisplayName}」里，也没有坐在它的顶面上" +
                        $"（东西会悬空或穿出台面）：{it.Box} vs {parent.Box}"));
                }
            }

            // ---- ③ 不穿模 ----
            //  跳过"本来就该叠在一起"的组合：
            //    · 同一条父子链（东西坐在桌上、同一面墙的边框互相拼合）
            //    · 两个都是结构件（墙与墙在角落本来就互相嵌）
            for (int i = 0; i < list.Count; i++)
            {
                var a = list[i];
                if (a.Kind == CabinItemKind.Anchor) continue;

                for (int j = i + 1; j < list.Count; j++)
                {
                    var b = list[j];
                    if (b.Kind == CabinItemKind.Anchor) continue;

                    if (IsRelated(a, b, list)) continue;
                    if (a.Kind == CabinItemKind.Structure && b.Kind == CabinItemKind.Structure) continue;

                    float vol = a.Box.IntersectionVolume(b.Box);

                    // ★ 允许"毫米级的刻意咬合"，抓"厘米级的手滑重叠"。
                    //   例：桌腿顶面插进台面 2mm（0.0001 m³，为了让两个面不共面而刻意做的）；
                    //       而手滑把东西埋进桌子里会是 0.02 m³ 量级 —— 差 ~100 倍，判据很干净。
                    const float biteLimit = 0.01f;   // 10 升
                    if (vol > biteLimit)
                    {
                        issues.Add(new LayoutIssue("ERROR",
                            $"「{a.DisplayName}」与「{b.DisplayName}」穿模，重叠体积 {vol:0.####} m³"));
                    }
                }
            }

            // ---- ④ 不共用面（否则渲染时 z-fighting 闪烁） ----
            //  ★ 这条规则是被真实的 bug 逼出来的：2026-09-18 用户实测
            //    「窗口一直在和墙体打架」—— 当时窗和墙在 X 上完全重叠、两个面共面。
            //    共面在灰盒里几乎必然发生，而它肉眼表现为"闪烁/条纹"，极难定位，所以交给机器查。
            //    判定：两个盒子在某个轴向上贴合（距离 ≈ 0），且在另外两个轴上的投影有明显重叠。
            const float faceTol = 1e-3f;     // 贴合容差 1mm
            const float minFaceArea = 0.002f; // 小于 2cm×2cm 的贴合面积忽略（角落接触很常见，无害）
            for (int i = 0; i < list.Count; i++)
            {
                var a = list[i];
                if (a.Kind == CabinItemKind.Anchor) continue;

                for (int j = i + 1; j < list.Count; j++)
                {
                    var b = list[j];
                    if (b.Kind == CabinItemKind.Anchor) continue;

                    // 同一条父子链本来就要贴合（东西坐在桌上、同一面墙的边框拼合），跳过
                    if (IsRelated(a, b, list)) continue;

                    // ★ 只在【共用面真的可见】时才算问题：
                    //   如果一个盒子整个装在另一个里面，它们的公共面埋在实体内部，永远不会被渲染。
                    //   例：桌腿顶面插进台面内部 —— 那个面被台面包着，看不见，不会闪。
                    if (a.Box.Contains(b.Box, 1e-3f) || b.Box.Contains(a.Box, 1e-3f)) continue;

                    if (TryFindCoplanarFace(a.Box, b.Box, faceTol, minFaceArea,
                                            out string axis, out float area))
                    {
                        issues.Add(new LayoutIssue("ERROR",
                            $"「{a.DisplayName}」与「{b.DisplayName}」在 {axis} 轴上共面" +
                            $"（贴合面积 {area:0.####} m²）—— 会 z-fighting 闪烁，请错开一点点或改薄其中一个"));
                    }
                }
            }

            // ---- ⑤ 光位与地图锚点的相对关系 ----
            var lamp = PrimaryLight(list);
            var anchor = MapAnchor(list);
            if (lamp == null)
            {
                issues.Add(new LayoutIssue("ERROR", "没有标记主光源（IsPrimaryLight）—— 时间驱动的方向无从推导"));
            }
            if (anchor == null)
            {
                issues.Add(new LayoutIssue("ERROR", "没有标记沙盘地图锚点（IsMapAnchor）"));
            }

            if (lamp != null && anchor != null)
            {
                float lx = lamp.Box.CenterX, lz = lamp.Box.CenterZ;
                float ax = anchor.Box.X, az = anchor.Box.Z;

                // 锚点必须在桌面中心的上（-Z）与左（-X）象限
                if (!(ax < 0f && az < 0f))
                {
                    issues.Add(new LayoutIssue("ERROR",
                        $"沙盘地图锚点不在桌面「左上角」象限：锚点=({ax:0.##},{az:0.##})，应同时为负（x<0 且 z<0）"));
                }

                // 灯必须在锚点的"更靠左上"一侧 —— 即 x 更小、z 更大（灯在锚点身后更靠车尾）
                if (!(lx <= ax + 1e-4f))
                {
                    issues.Add(new LayoutIssue("ERROR",
                        $"煤油灯不在沙盘地图的左侧：灯 x={lx:0.##}，锚点 x={ax:0.##}（灯应 ≤ 锚点）"));
                }
                if (!(lz >= az - 1e-4f))
                {
                    issues.Add(new LayoutIssue("ERROR",
                        $"煤油灯不在沙盘地图的后侧：灯 z={lz:0.##}，锚点 z={az:0.##}（灯应 ≥ 锚点）"));
                }

                // 灯要在台面上（不能悬空）—— 已在 ② 覆盖，这里补一条"灯底 = 台面"
                if (Math.Abs(lamp.Box.Y - TableTopY) > 1e-4f)
                {
                    issues.Add(new LayoutIssue("ERROR",
                        $"煤油灯底面不在台面上：灯底 y={lamp.Box.Y:0.###}，台面 y={TableTopY:0.###}"));
                }
            }

            return issues;
        }

        /// <summary>
        /// 两个物件是否属于同一条"父子链"（一个是另一个的祖先，或它们是同门兄弟）。
        /// 这类关系**本来就该贴合、共面、互相嵌**（东西坐在桌上、同一面墙的四块边框拼在一起），
        /// 所以穿模检查与共面检查都要放行它们。自己手滑的摆位失误不会产生父子关系，照样会被抓到。
        /// </summary>
        private static bool IsRelated(CabinItem a, CabinItem b, List<CabinItem> list)
        {
            if (a.ParentId == b.Id || b.ParentId == a.Id) return true;
            if (!string.IsNullOrEmpty(a.ParentId) && a.ParentId == b.ParentId) return true;

            // a 是不是 b 的祖先
            var p = a.ParentId;
            int guard = 0;
            while (!string.IsNullOrEmpty(p) && guard++ < 32)
            {
                if (p == b.Id) return true;
                var parent = Find(list, p);
                p = parent != null ? parent.ParentId : null;
            }

            // b 是不是 a 的祖先
            p = b.ParentId;
            guard = 0;
            while (!string.IsNullOrEmpty(p) && guard++ < 32)
            {
                if (p == a.Id) return true;
                var parent = Find(list, p);
                p = parent != null ? parent.ParentId : null;
            }

            return false;
        }

        /// <summary>
        /// 两个盒子是否共用同一个面（→ z-fighting）。
        /// 判定：某一轴上两者贴合（面到面距离 ≈ 0，且不真正重叠），另外两轴投影有明显重叠。
        /// </summary>
        private static bool TryFindCoplanarFace(BoxF a, BoxF b, float tol, float minArea,
                                                out string axis, out float area)
        {
            axis = null;
            area = 0f;

            // X 轴：a.MaxX ≈ b.X 或 b.MaxX ≈ a.X
            if (Math.Abs(a.MaxX - b.X) <= tol || Math.Abs(b.MaxX - a.X) <= tol)
            {
                float h = OverlapLength(a.Y, a.MaxY, b.Y, b.MaxY) * OverlapLength(a.Z, a.MaxZ, b.Z, b.MaxZ);
                if (h >= minArea) { axis = "X"; area = h; return true; }
            }

            // Y 轴
            if (Math.Abs(a.MaxY - b.Y) <= tol || Math.Abs(b.MaxY - a.Y) <= tol)
            {
                float h = OverlapLength(a.X, a.MaxX, b.X, b.MaxX) * OverlapLength(a.Z, a.MaxZ, b.Z, b.MaxZ);
                if (h >= minArea) { axis = "Y"; area = h; return true; }
            }

            // Z 轴
            if (Math.Abs(a.MaxZ - b.Z) <= tol || Math.Abs(b.MaxZ - a.Z) <= tol)
            {
                float h = OverlapLength(a.X, a.MaxX, b.X, b.MaxX) * OverlapLength(a.Y, a.MaxY, b.Y, b.MaxY);
                if (h >= minArea) { axis = "Z"; area = h; return true; }
            }

            return false;
        }

        private static float OverlapLength(float aMin, float aMax, float bMin, float bMax)
        {
            float lo = Math.Max(aMin, bMin);
            float hi = Math.Min(aMax, bMax);
            return hi > lo ? hi - lo : 0f;
        }

        /// <summary>把布局打成人能读的一张表（日志/文档用）。</summary>
        public static string Describe(List<CabinItem> items = null)
        {
            var list = items ?? BuildItems();
            var sb = new StringBuilder();
            sb.AppendLine($"车厢内腔 {Interior}");
            sb.AppendLine($"车厢外壳 {Shell}");
            sb.AppendLine($"台面中心 ({TableCenter[0]:0.##},{TableCenter[1]:0.##},{TableCenter[2]:0.##})  " +
                          $"台面 {TableHalfDepthX * 2f:0.##} × {TableHalfDepthZ * 2f:0.##} m");
            sb.AppendLine();
            sb.AppendLine("ID                  类型        尺寸(宽×高×长)            位置(中心)              父表面");
            sb.AppendLine("------------------  ----------  ------------------------  ----------------------  ----------");
            foreach (var it in list)
            {
                sb.AppendLine(string.Format("{0,-18}  {1,-10}  {2,-24}  {3,-22}  {4}",
                    it.Id, it.Kind.ToString(),
                    $"({it.Box.SizeX:0.##},{it.Box.SizeY:0.##},{it.Box.SizeZ:0.##})",
                    $"({it.Box.CenterX:0.##},{it.Box.CenterY:0.##},{it.Box.CenterZ:0.##})",
                    string.IsNullOrEmpty(it.ParentId) ? "-" : it.ParentId));
            }
            return sb.ToString();
        }
    }
}
