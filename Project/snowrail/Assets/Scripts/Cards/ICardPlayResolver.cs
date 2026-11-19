// =============================================================================
// ICardPlayResolver.cs - 可替换的出牌判定/效果钩子
//
// Cards 只依赖此接口，不引用事件、战斗或资源系统的具体实现。
// 原型阶段可保持 null：此时基础合法牌直接算打成功，不强制额外效果。
// TryResolvePlay 返回 false 时，HandCardSystem 会拒绝这次出牌。
// =============================================================================
using Snowrail.Core;

namespace Snowrail.Cards
{
    public interface ICardPlayResolver
    {
        bool TryResolvePlay(CardInstance instance, GameState state, out string failureReason);
    }
}
