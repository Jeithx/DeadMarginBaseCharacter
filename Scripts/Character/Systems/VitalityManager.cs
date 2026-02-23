using UnityEngine;

namespace SertKapital.Character
{
    /// <summary>
    /// Stamina, Can ve T�kenmi�lik (Exhaustion) durumlar�n� y�netir.
    /// Ref: Sert Kapital PDF - Sayfa 3 (Vital Stats) & Sayfa 65 (Malbora)
    /// </summary>
    [RequireComponent(typeof(WeightSystem))]
    public class VitalityManager : MonoBehaviour, IVitalitySystem
    {
        [Header("References")]
        private WeightSystem _weightSystem;
        // State bilgisini okumak i�in Controller'a ihtiyac�m�z var
        private IMovementStateReader _movementReader;

        [Header("Settings (PDF Page 3)")]
        [SerializeField] private float baseMaxStamina = 100f;
        private float _gracePeriodTimer = 0f;
        
        [Header("Health Settings (PDF Page 2)")]
        [SerializeField] private float baseMaxHealth = 100f;
        [SerializeField] private float _currentHealth;
        [SerializeField] private bool _isBleeding;

        public float CurrentHealth => _currentHealth;
        public float MaxHealthHealth => baseMaxHealth; // Interface'de MaxHealth adını verdik, çakışmasın diye stamina max ile
        public bool IsBleeding => _isBleeding;
        public float MaxHealth => baseMaxHealth;

        [Header("Regeneration Rates (Units/sec)")]
        [SerializeField] private float regenIdle = 12f;
        [SerializeField] private float regenCrouch = 6f;
        [SerializeField] private float regenWalk = 2.5f;

        [Header("Exhaustion Penalties")]
        [SerializeField] private float normalRegenDelay = 1.2f;
        [SerializeField] private float exhaustedRegenDelay = 4.5f;

        [Header("Debug / State")]
        [SerializeField] private float _currentStamina;
        [SerializeField] private bool _isExhausted;
        private float _regenTimer; // Hasar/Harcama sonras� bekleme s�resi

        // Dinamik T�kenmi�lik Takibi
        private float _staminaAtActionStart;
        private float _consumedInCurrentAction;
        private bool _isPerformingAction;

        // Malbora Gold Logic
        private bool _wasNicotineRushActive; // �nceki karedeki durum

        public float CurrentStamina => _currentStamina;
        public float MaxStamina => _weightSystem.IsNicotineRushActive ? 200f : baseMaxStamina;
        public bool IsExhausted => _isExhausted;

        private void Awake()
        {
            _weightSystem = GetComponent<WeightSystem>();
            _movementReader = GetComponent<IMovementStateReader>();
            _currentStamina = baseMaxStamina;
            _currentHealth = baseMaxHealth;
        }

        private void Update()
        {
            if (_gracePeriodTimer > 0)
            {
                _gracePeriodTimer -= Time.deltaTime;
            }
            HandleNicotineState(); // Malbora ge�i�lerini kontrol et
            HandleRegeneration();
        }

        /// <summary>
        /// Malbora Gold "Rush" ve "Crash" mant���n� y�netir.
        /// Ref: Page 65
        /// </summary>
        private void HandleNicotineState()
        {
            bool isRush = _weightSystem.IsNicotineRushActive;

            // Rush Ba�lang�c�: Stamina 200'e f�rlar
            if (isRush && !_wasNicotineRushActive)
            {
                _currentStamina = 200f;
                _isExhausted = false; // Adrenalin yorgunlu�u siler
            }
            // Rush Biti�i (Crash): Stamina 100'�n �zerindeyse yenilenme kilitlenir
            // Bu mant�k HandleRegeneration i�inde 'MaxStamina' kontrol�yle otomatik sa�lan�r.

            _wasNicotineRushActive = isRush;
        }

        private void HandleRegeneration()
        {
            // E�er aksiyon halindeysek (ko�ma/z�plama) yenilenme olmaz
            if (_isPerformingAction) return;

            // Malbora Crash: Rush bitti ama stamina hala 100'�n �st�ndeyse yenilenme (Regen Lock)
            if (!_weightSystem.IsNicotineRushActive && _currentStamina > baseMaxStamina) return;

            // Bekleme s�resi (Delay) sayac�
            if (_regenTimer > 0)
            {
                _regenTimer -= Time.deltaTime;
                return;
            }

            // Stamina doluysa i�lem yapma
            if (_currentStamina >= MaxStamina)
            {
                _currentStamina = MaxStamina;
                _isExhausted = false; // Tam doldu�unda t�kenmi�lik ge�er
                return;
            }

            // 1. Baz Yenilenme H�z�n� Se� (State'e g�re)
            float baseRegen = regenIdle;
            if (_movementReader != null)
            {
                switch (_movementReader.CurrentState)
                {
                    case MovementState.Crouch: baseRegen = regenCrouch; break;
                    case MovementState.Walking: baseRegen = regenWalk; break;
                    case MovementState.Idle: baseRegen = regenIdle; break;
                    default: baseRegen = regenIdle; break;
                }
            }

            // 2. A��rl�k Cezas� Uygula (Regen Penalty)
            // Form�l: regen_final = regen_base * (1 / (1 + (0.005 * W^1.5)))
            // Ref: Page 4
            float weight = _weightSystem.GetEffectiveWeight();
            float penaltyDenominator = 1.0f + (0.005f * Mathf.Pow(weight, 1.5f));
            float finalRegen = baseRegen * (1.0f / penaltyDenominator);

            _currentStamina += finalRegen * Time.deltaTime;
        }

        #region Interface Methods

        public bool CanSprint()
        {
            // E�er Rush modundaysak s�n�rs�z enerji
            if (_weightSystem.IsNicotineRushActive) return true;

            // T�kenmi�se ko�amazs�n, ama y�r�meye devam edersin
            return _currentStamina > 0;
        }

        public bool CanJump()
        {
            if (_weightSystem.IsNicotineRushActive) return true;
            
            // Eski sabit değer yerine, artık ağırlığa göre değişen zıplama maliyetini kontrol ediyoruz.
            return _currentStamina >= GetDynamicJumpCost();
        }

        public void NotifyActionStart()
        {
            if (_isPerformingAction) return;

            _isPerformingAction = true;

            // Eğer 1.5 saniyelik "Hafıza" süresi dolduysa, bunu yeni bir efor sayıp staminayı sıfırdan ölçüyoruz.
            if (_gracePeriodTimer <= 0f)
            {
                _staminaAtActionStart = _currentStamina; 
                _consumedInCurrentAction = 0f;
            }
            // NOT: Süre dolmadıysa hiçbir şeyi sıfırlamıyoruz!
            // Böylece oyuncu dur-kalk yapsa bile eski harcamasının üstüne eklenmeye devam edecek.

            _gracePeriodTimer = 0f; // Eylem başladı, zamanlayıcıyı durdur
        }

        public void NotifyActionEnd()
        {
            _isPerformingAction = false;

            _regenTimer = _isExhausted ? exhaustedRegenDelay : normalRegenDelay;
            
            // Eylem bittiği an Dur-Kalk hafıza sayacını başlat (GDD: 1.5 sn)
            _gracePeriodTimer = 1.5f; 
        }

        public void ConsumeSprintFrame()
        {
            if (_weightSystem.IsNicotineRushActive) return;

            // Koşma maliyetini artık sabit değil, ağırlık bandından dinamik çekiyoruz
            float sprintCost = GetDynamicSprintCost();
            float cost = sprintCost * Time.deltaTime;
            
            _currentStamina -= cost;
            _consumedInCurrentAction += cost;

            CheckDynamicExhaustion();

            if (_currentStamina < 0) _currentStamina = 0;
        }

        public void ConsumeJump()
        {
            if (_weightSystem.IsNicotineRushActive) return;

            // Zıplama maliyetini ağırlık bandından dinamik çekiyoruz
            float jumpCost = GetDynamicJumpCost();
            _currentStamina -= jumpCost;
            _consumedInCurrentAction += jumpCost; // Zıplama da exhaustion (tükenmişlik) biriktirir

            _regenTimer = _isExhausted ? exhaustedRegenDelay : normalRegenDelay;
            CheckDynamicExhaustion();
        }

        // --- GDD SAYFA 1: AĞIRLIĞA GÖRE DİNAMİK STAMİNA MALİYETLERİ ---
        private float GetDynamicSprintCost()
        {
            WeightSystem.WeightBand band = _weightSystem.GetCurrentBand();
            if (band == WeightSystem.WeightBand.Light) return 8f;
            if (band == WeightSystem.WeightBand.Medium) return 11f;
            if (band == WeightSystem.WeightBand.Heavy) return 15f;
            return 0f; // Overloaded (35kg+) bandında sprint atılamaz
        }

        private float GetDynamicJumpCost()
        {
            WeightSystem.WeightBand band = _weightSystem.GetCurrentBand();
            if (band == WeightSystem.WeightBand.Light) return 15f;
            if (band == WeightSystem.WeightBand.Medium) return 20f;
            if (band == WeightSystem.WeightBand.Heavy) return 28f;
            return 0f; // Overloaded bandında zıplanamaz
        }

        /// <summary>
        /// Dinamik T�kenmi�lik Kontrol�
        /// Ref: Page 3 - Dynamic Exhaustion Logic
        /// Kural: Harcanan > Ba�lang�� / 2 ise ceza tetiklenir.
        /// </summary>
        private void CheckDynamicExhaustion()
        {
            if (_isExhausted) return; // Zaten ceza yedik

            float limit = _staminaAtActionStart / 2.0f;

            if (_consumedInCurrentAction > limit)
            {
                TriggerExhaustion();
            }
        }

        private void TriggerExhaustion()
        {
            _isExhausted = true;
            // G�rsel/��itsel efektler burada tetiklenecek (Event sistemi ile)
            // �rn: FOV daralmas�, Nefes sesi.
            Debug.LogWarning("EXHAUSTION TRIGGERED! Regen Delay increased.");
        }

        #endregion
        
        // --- CAN SİSTEMİ METOTLARI ---
        public void TakeDamage(float amount)
        {
            _currentHealth -= amount;
            if (_currentHealth <= 0)
            {
                _currentHealth = 0;
                Debug.LogWarning("KARAKTER ÖLDÜ! (Ölüm ekranı veya ragdoll buraya bağlanacak)");
            }
        }

        public void Heal(float amount)
        {
            // GDD kuralı: Can sadece tıbbi ekipmanla yenilenir (otomatik yenilenme yok)
            _currentHealth += amount;
            if (_currentHealth > baseMaxHealth)
            {
                _currentHealth = baseMaxHealth;
            }
        }

        public void SetBleeding(bool state)
        {
            _isBleeding = state;
            if (_isBleeding)
            {
                Debug.LogWarning("KARAKTER KANIYOR! (AR HUD ve UI güncellenecek)");
            }
        }
    }
}