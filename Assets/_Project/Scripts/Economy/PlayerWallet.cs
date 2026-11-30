using SundownCounty.Core;
using UnityEngine;

namespace SundownCounty.Economy
{
    /// <summary>The player's cash. All earning/spending goes through here (HUD listens via GameEvents.MoneyChanged).</summary>
    public class PlayerWallet : MonoBehaviour
    {
        [SerializeField] int money;
        public int Money => money;

        void Start() => GameEvents.RaiseMoneyChanged(money, 0);

        public void Add(int amount)
        {
            if (amount == 0) return;
            money = Mathf.Max(0, money + amount);
            GameEvents.RaiseMoneyChanged(money, amount);
        }

        public bool TrySpend(int amount)
        {
            if (amount > money) return false;
            Add(-amount);
            return true;
        }

        public void Set(int amount) { int d = amount - money; money = Mathf.Max(0, amount); GameEvents.RaiseMoneyChanged(money, d); }
    }
}
