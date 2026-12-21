using UnityEngine;

namespace NightOwl.Net
{
    // How a collected drop is shared between co-op players. Still a design decision (user: shared / individual /
    // split / contribution), so it is a strategy object the host swaps in one line.
    public interface ILootDistribution
    {
        string Name { get; }
        // host only: `collector` = player slot that touched the drop
        void Grant(PickupKind kind, int amount, byte collector, NONetSession net);
    }

    // Default: team credit pool, EXP to everyone, consumables to the collector.
    public class SharedLoot : ILootDistribution
    {
        public string Name => "공유";

        public void Grant(PickupKind kind, int amount, byte collector, NONetSession net)
        {
            switch (kind)
            {
                case PickupKind.Credits:
                    NOPickup.GrantLocal(kind, amount, NOGame.Instance.Player);   // pool lives on the host, mirrored by GameState
                    break;
                case PickupKind.Exp:
                    NOPickup.GrantLocal(kind, amount, NOGame.Instance.Player);
                    net.SendGrantToAll(kind, amount);
                    break;
                default:
                    net.GrantTo(collector, kind, amount);
                    break;
            }
        }
    }

    // Alternative: whoever picks it up keeps the EXP (credits stay pooled).
    public class IndividualLoot : ILootDistribution
    {
        public string Name => "개별";

        public void Grant(PickupKind kind, int amount, byte collector, NONetSession net)
        {
            if (kind == PickupKind.Credits) NOPickup.GrantLocal(kind, amount, NOGame.Instance.Player);
            else net.GrantTo(collector, kind, amount);
        }
    }

    // Alternative: EXP split evenly between everyone connected.
    public class SplitLoot : ILootDistribution
    {
        public string Name => "분할";

        public void Grant(PickupKind kind, int amount, byte collector, NONetSession net)
        {
            if (kind == PickupKind.Credits) { NOPickup.GrantLocal(kind, amount, NOGame.Instance.Player); return; }
            if (kind != PickupKind.Exp) { net.GrantTo(collector, kind, amount); return; }
            int share = Mathf.Max(1, Mathf.RoundToInt(amount / (float)net.PlayerCount));
            NOPickup.GrantLocal(kind, share, NOGame.Instance.Player);
            net.SendGrantToAll(kind, share);
        }
    }
}
