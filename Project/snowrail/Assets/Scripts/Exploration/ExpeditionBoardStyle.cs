using UnityEngine;

namespace Snowrail.Exploration
{
    [CreateAssetMenu(menuName = "Snowrail/探险/冬日棋盘美术")]
    public sealed class ExpeditionBoardStyle : ScriptableObject
    {
        public Shader surfaceShader;
        [Header("格子与未知区域")]
        public Color snow = new Color(.71f, .77f, .80f);
        public Color forestSnow = new Color(.60f, .69f, .72f);
        public Color ice = new Color(.38f, .53f, .60f);
        public Color rim = new Color(.29f, .37f, .42f);
        public Color unknown = new Color(.24f, .32f, .38f);
        public Color frame = new Color(.20f, .23f, .25f);
        [Min(.5f)] public float revealRadius = 2.7f;
        [Min(.1f)] public float revealSoftness = .8f;
        [Range(.90f, .995f)] public float tileInset = .978f;
        [Range(.05f, .5f)] public float bevel = .055f;
        [Header("与沙盘同源的树棋子")]
        public GameObject[] trees;
        [Range(0, 1)] public float treeChance = .35f;
        public Vector2 treeHeight = new Vector2(.85f, 1.35f);
    }
}
