using UnityEngine;

namespace DongA.UI
{
    /// <summary>
    /// HomePanel-owned references used by Login Reward effects. Keeping these on
    /// the HomePanel prefab prevents target selection from depending on scene searches.
    /// </summary>
    public class LoginRewardEffectTargets : MonoBehaviour
    {
        [SerializeField] private CoinUI coinUI;
        [SerializeField] private HeartUI heartUI;

        public static LoginRewardEffectTargets Active { get; private set; }
        public CoinUI CoinUI => coinUI;
        public HeartUI HeartUI => heartUI;

        private void OnEnable() => Active = this;

        private void OnDisable()
        {
            if (Active == this) Active = null;
        }
    }
}
