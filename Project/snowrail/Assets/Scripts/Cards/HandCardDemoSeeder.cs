using UnityEngine;
using Snowrail.Core;

namespace Snowrail.Cards
{
    /// <summary>
    /// 原型验证用的可选发牌器。把它挂到任意场景空物体，再把 Assets/Data/Cards
    /// 下的图纸拖进 Starting Cards；它不会改变 GameState 的结构，也不会在正式系统
    /// 中自动发牌。只在手牌为空时发一次，切场景不会重复添加。
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class HandCardDemoSeeder : MonoBehaviour
    {
        [SerializeField] private CardData[] _startingCards;
        [SerializeField] private string _ownerId;
        [SerializeField] private bool _onlyWhenHandIsEmpty = true;

        private bool _seeded;

        private void Start() => SeedIfReady();

        [ContextMenu("Seed Hand Cards")]
        public void SeedIfReady()
        {
            if (_seeded || Services.Hand == null || _startingCards == null || _startingCards.Length == 0)
                return;
            if (_onlyWhenHandIsEmpty && Services.Hand.Hand.Count > 0) return;

            for (int i = 0; i < _startingCards.Length; i++)
                if (_startingCards[i] != null) Services.Hand.Add(_startingCards[i], CardZone.Hand, _ownerId);
            _seeded = true;
        }
    }
}
