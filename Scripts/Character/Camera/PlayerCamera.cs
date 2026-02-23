using UnityEngine;

namespace SertKapital.Character
{
    /// <summary>
    /// Karakterin kamera kontrollerini, Headbob efektini ve FOV de�i�imlerini y�netir.
    /// G�ncelleme: Headbob ba�lang�� ve biti� ge�i�leri art�k Lerp ile yumu�at�ld�.
    /// Ref: Sert Kapital PDF - Sayfa 2 (Kamera Hissiyat�) & Sayfa 3 (Vital Stats - Exhaustion)
    /// </summary>
    public class PlayerCamera : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private Transform playerBody; // Karakterin kendisi (Sa�a/Sola d�necek)
        [SerializeField] private Transform cameraHolder; // Kameran�n pivot noktas� (Headbob i�in)

        // State ve Vitality okumak i�in referanslar
        private IMovementStateReader _movementReader;
        private IVitalitySystem _vitalitySystem;

        [Header("Mouse Settings")]
        [SerializeField] private float mouseSensitivity = 100f;
        [SerializeField] private float lookXLimit = 85f;

        [Header("Game Feel - Camera Lag (PDF Page 2)")]
        // De�erler ne kadar d���kse kamera o kadar "a��r/gecikmeli" d�ner.
        // PDF: Crouch (25), Walk (12), Sprint (8)
        [SerializeField] private float lagCrouch = 25f;
        [SerializeField] private float lagWalk = 12f;
        [SerializeField] private float lagSprint = 8f;

        [Header("FOV Settings (PDF Page 2 & 3)")]
        [SerializeField] private float baseFOV = 60f;
        [SerializeField] private float sprintFOVMultiplier = 1.10f; // %10 art��
        [SerializeField] private float exhaustionFOVMultiplier = 0.85f; // Daralma (Dolly Zoom hissi)
        [SerializeField] private float fovChangeSpeed = 5f;

        [Header("Headbob Settings")]
        [SerializeField] private float bobFrequency = 14f; // Ad�m s�kl���
        [SerializeField] private float bobAmplitude = 0.05f; // Sallant� �iddeti
        [SerializeField] private float bobSwayAngle = 0.5f; // Sa�a sola yatma
        [SerializeField] private float bobSmoothing = 10f; // Ge�i� yumu�akl��� (Start/Stop snap fix)

        // Private State
        private float _xRotation = 0f;
        private Vector2 _currentMouseLook;
        private Vector2 _smoothMouse; // Lag i�in filtrelenmi� input
        private float _defaultYPos; // Headbob i�in ba�lang�� y�ksekli�i
        private float _timer; // Headbob sin�s dalgas� i�in zamanlay�c�
        private Camera _cam; // Unity Camera bile�eni

        private void Awake()
        {
            _cam = GetComponentInChildren<Camera>();

            // E�er cameraHolder atanmad�ysa uyar� ver veya objeyi kullan
            if (cameraHolder == null)
            {
                cameraHolder = transform.parent; // Genelde kamera bir holder'�n i�indedir
                if (cameraHolder == null) cameraHolder = transform; // Yoksa kendisi
            }

            _defaultYPos = cameraHolder.localPosition.y;

            // Karakter �zerindeki interfaceleri bul
            if (playerBody != null)
            {
                _movementReader = playerBody.GetComponent<IMovementStateReader>();
                _vitalitySystem = playerBody.GetComponent<IVitalitySystem>();
            }

            // Fare imlecini kilitle
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }

        private void Update()
        {
            HandleLook();
            HandleHeadbob();
            HandleFOV();
        }

        private void HandleLook()
        {
            float mouseX = Input.GetAxis("Mouse X") * mouseSensitivity * Time.deltaTime;
            float mouseY = Input.GetAxis("Mouse Y") * mouseSensitivity * Time.deltaTime;

            // 1. Duruma g�re Lag (Gecikme) de�erini se� [Ref: Page 2]
            float currentLerp = lagWalk; // Varsay�lan

            if (_movementReader != null)
            {
                switch (_movementReader.CurrentState)
                {
                    case MovementState.Crouch:
                        currentLerp = lagCrouch; // 25 (�ok keskin)
                        break;
                    case MovementState.Sprinting:
                        currentLerp = lagSprint; // 8 (Kaotik/Y�zer gezer)
                        break;
                    default:
                        currentLerp = lagWalk;   // 12 (A��rl�kl�)
                        break;
                }
            }

            // 2. Input Yumu�atma (Lag Uygulamas�)
            Vector2 targetMouse = new Vector2(mouseX, mouseY);
            _smoothMouse = Vector2.Lerp(_smoothMouse, targetMouse, currentLerp * Time.deltaTime);

            // 3. Rotasyonu Uygula
            _xRotation -= _smoothMouse.y;
            _xRotation = Mathf.Clamp(_xRotation, -lookXLimit, lookXLimit);

            // Kameray� yukar�/a�a�� d�nd�r (X ekseni) - Holder'a de�il kameran�n kendisine uyguluyoruz ki Bob bozulmas�n
            // Ancak yap�m�zda CameraHolder pivot, MainCamera onun i�inde child.
            // Rotasyonu Holder'a veriyoruz ��nk� Bob localPosition ile oynuyor.
            cameraHolder.localRotation = Quaternion.Euler(_xRotation, 0f, 0f);

            // G�vdeyi sa�a/sola d�nd�r (Y ekseni)
            playerBody.Rotate(Vector3.up * _smoothMouse.x);
        }

    private void HandleHeadbob()
        {
            if (_movementReader == null) return;

            Vector3 targetPosition = new Vector3(0, _defaultYPos, 0);

            // 1. Eğer Yürüyorsak / Koşuyorsak (Havada değilsek)
            if (_movementReader.CurrentSpeed > 0.1f && _movementReader.IsGrounded)
            {
                float speedMultiplier = (_movementReader.CurrentState == MovementState.Sprinting) ? 1.5f : 1f;
                _timer += Time.deltaTime * bobFrequency * speedMultiplier;

                float currentAmp = bobAmplitude;
                if (_movementReader.CurrentState == MovementState.Crouch) currentAmp *= 0.2f;
                else if (_movementReader.CurrentState == MovementState.Sprinting) currentAmp *= 1.5f;

                // DÜZELTME 1: Cosine yerine Sinüs kullanıyoruz ki "W"ye basıldığı an kamera yana sıçramasın (Snap fix).
                float bobY = _defaultYPos + Mathf.Sin(_timer) * currentAmp;
                float bobX = Mathf.Sin(_timer / 2f) * currentAmp * 2f; 

                targetPosition = new Vector3(bobX, bobY, 0);
                
                // DÜZELTME 2: Yürürken dalgayı sönümlememek için kamerayı hedefe çok daha keskin/hızlı yapıştırıyoruz.
                // Bu sayede ayak yere değdiğindeki o "tok" hissiyat (impact) geri geliyor.
                cameraHolder.localPosition = Vector3.Lerp(cameraHolder.localPosition, targetPosition, Time.deltaTime * (bobSmoothing * 3f));
            }
            // 2. Eğer Duruyorsak veya Havadaysak
            else
            {
                // Durduğumuzda yavaşça ve yumuşakça merkeze dön
                _timer = 0;
                cameraHolder.localPosition = Vector3.Lerp(cameraHolder.localPosition, targetPosition, Time.deltaTime * bobSmoothing);
            }

            // Z ekseninde hafif tilt (Sway) - Bu kısım sağa sola dönüşteki yatma hissi, aynen kalıyor
            float tiltTarget = -Input.GetAxis("Horizontal") * bobSwayAngle;
            Quaternion targetTilt = Quaternion.Euler(_xRotation, 0, tiltTarget);
            cameraHolder.localRotation = Quaternion.Slerp(cameraHolder.localRotation, targetTilt, Time.deltaTime * bobSmoothing);
        }

        private void HandleFOV()
        {
            float targetFOV = baseFOV;

            // �ncelik S�ras�: Exhaustion > Sprint

            // 1. T�kenmi�lik (Exhaustion) Kontrol� [Ref: Page 3]
            if (_vitalitySystem != null && _vitalitySystem.IsExhausted)
            {
                targetFOV = baseFOV * exhaustionFOVMultiplier;
            }
            // 2. Ko�ma Kontrol� [Ref: Page 2]
            else if (_movementReader != null && _movementReader.CurrentState == MovementState.Sprinting)
            {
                targetFOV = baseFOV * sprintFOVMultiplier;
            }

            // Lerp ile yumu�ak ge�i�
            _cam.fieldOfView = Mathf.Lerp(_cam.fieldOfView, targetFOV, fovChangeSpeed * Time.deltaTime);
        }
    }
}