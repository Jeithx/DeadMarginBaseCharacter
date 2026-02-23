namespace SertKapital.Character
{
    public interface IVitalitySystem
    {
        float CurrentStamina { get; }
        float MaxStamina { get; }
        bool IsExhausted { get; } // T�kenmi�lik cezas� aktif mi?
        
        // GDD Sayfa 2: Yaşamsal Değerler
        float CurrentHealth { get; }
        float MaxHealth { get; }
        bool IsBleeding { get; } // Kanama durumu

        // Can etkileşimleri
        void TakeDamage(float amount);
        void Heal(float amount);
        void SetBleeding(bool state);

        // Eylemleri kontrol et
        bool CanSprint();
        bool CanJump();

        // T�ketim komutlar�
        void ConsumeSprintFrame(); // Her karede �a�r�l�r
        void ConsumeJump();        // Anl�k �a�r�l�r

        // Eylem ba�lang�� bildirimi (Dynamic Exhaustion i�in)
        void NotifyActionStart();
        void NotifyActionEnd();
    }
}