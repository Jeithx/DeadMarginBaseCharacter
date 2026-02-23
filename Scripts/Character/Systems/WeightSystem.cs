using UnityEngine;

namespace SertKapital.Character
{
    /// <summary>
    /// Bu s�n�f, karakterin a��rl���na g�re h�z ve ivme cezalar�n� hesaplar.
    /// Referans: Sert Kapital PDF - Sayfa 3 & 4
    /// </summary>
    public class WeightSystem : MonoBehaviour
    {
        [Header("Data Source")]
        // Test i�in buraya DebugWeightProvider, ger�ek oyun i�in InventoryManager gelecek.
        [SerializeField] private MonoBehaviour weightProviderSource;
        private IWeightProvider _weightProvider;

        [Header("Constants (PDF Page 6-8)")]
      
        // Ko�ma ve Z�plama yasa�� s�n�r�
        private const float WEIGHT_HARD_CAP = 35.0f;

        [Header("Debug / State")]
        [SerializeField] private float _currentWeight;
        public bool IsNicotineRushActive = false; // Malbora Gold etkisi

        private void Awake()
        {
            if (weightProviderSource is IWeightProvider provider)
            {
                _weightProvider = provider;
            }
            else
            {
                Debug.LogError("WeightSystem: Ge�erli bir IWeightProvider atanmad�!");
            }
        }

        private void Update()
        {
            if (_weightProvider != null)
            {
                _currentWeight = _weightProvider.GetTotalWeight();
            }
        }

        /// <summary>
        /// Efektif a��rl��� d�nd�r�r. Malbora Gold (Rush) varsa a��rl�k 0 say�l�r.
        /// Ref: Page 65 - Malbora Gold
        /// </summary>
        public float GetEffectiveWeight()
        {
            return IsNicotineRushActive ? 0f : _currentWeight;
        }
        
        // 1. Ağırlık Bantlarımızı Tanımlıyoruz
        public enum WeightBand
        {
            Light,      // 0-15 kg
            Medium,     // 15-25 kg
            Heavy,      // 25-35 kg
            Overloaded  // 35+ kg
        }

        // 2. O anki ağırlığa bakıp hangi bantta olduğumuzu buluyoruz
        public WeightBand GetCurrentBand()
        {
            float w = GetEffectiveWeight();
            if (w <= 15.0f) return WeightBand.Light;
            if (w <= 25.0f) return WeightBand.Medium;
            if (w <= 35.0f) return WeightBand.Heavy;
            return WeightBand.Overloaded;
        }

        // 3. GDD'deki Hız Tablosu (Sayfa 1)
        public float GetSpeed(MovementState state)
        {
            WeightBand band = GetCurrentBand();

            switch (state)
            {
                case MovementState.Walking:
                    if (band == WeightBand.Light) return 4.5f;
                    if (band == WeightBand.Medium) return 3.8f;
                    if (band == WeightBand.Heavy) return 3.0f;
                    return 2.2f; // Overloaded

                case MovementState.Sprinting:
                    if (band == WeightBand.Light) return 8.2f;
                    if (band == WeightBand.Medium) return 6.8f;
                    if (band == WeightBand.Heavy) return 5.2f;
                    return 0f; // Overloaded (35kg üstü koşmak yasak)

                case MovementState.Crouch:
                    // Eğilme hızı dokümanda yok, yürümenin yarısı gibi mantıklı bir oran veriyoruz
                    if (band == WeightBand.Light) return 2.2f;
                    if (band == WeightBand.Medium) return 1.8f;
                    if (band == WeightBand.Heavy) return 1.4f;
                    return 1.0f; 

                default:
                    return 0f;
            }
        }

        // 4. İvme (Hızlanma Hissi) Tablosu
        public float GetAcceleration()
        {
            WeightBand band = GetCurrentBand();
            if (band == WeightBand.Light) return 3.5f;
            if (band == WeightBand.Medium) return 2.8f;
            if (band == WeightBand.Heavy) return 2.0f;
            return 1.5f; // Overloaded (Ağırlaştıkça daha yavaş hızlanır)
        }
        

        /// <summary>
        /// 35kg �zerindeyse ko�ma yasaklan�r.
        /// Ref: Page 4 - Limits
        /// </summary>
        public bool CanSprint()
        {
            // Rush modundaysak limitler kalkar
            if (IsNicotineRushActive) return true;
            return _currentWeight <= WEIGHT_HARD_CAP;
        }

        /// <summary>
        /// 35kg �zerindeyse z�plama yasaklan�r.
        /// Ref: Page 4 - Limits
        /// </summary>
        public bool CanJump()
        {
            if (IsNicotineRushActive) return true;
            return _currentWeight <= WEIGHT_HARD_CAP;
        }
        
        // GDD Sayfa 1: Zıplama Yüksekliği Tablosu
        public float GetJumpHeight()
        {
            WeightBand band = GetCurrentBand();
            if (band == WeightBand.Light) return 1.3f;
            if (band == WeightBand.Medium) return 1.1f;
            if (band == WeightBand.Heavy) return 0.85f;
            return 0f; // Overloaded (35kg+) zıplayamaz
        }
    }
}