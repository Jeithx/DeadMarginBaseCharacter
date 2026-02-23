using UnityEngine;

namespace SertKapital.Character
{
    [RequireComponent(typeof(CharacterController))]
    [RequireComponent(typeof(WeightSystem))]
    [RequireComponent(typeof(VitalityManager))]
    public class SertKapitalController : MonoBehaviour, IMovementStateReader
    {
        [Header("References")]
        private CharacterController _controller;
        private WeightSystem _weightSystem;
        private IVitalitySystem _vitalitySystem; // Yeni eklenen sistem
        
        [Header("Inventory State (GDD Page 4)")]
        [Tooltip("İleride Envanter sistemi burayı true/false yapacak")]
        public bool isHoldingTwoHandedItem = false;

        [Header("Base Settings (0kg Refs)")]
        [SerializeField] private float gravity = 18.0f;
        [SerializeField] private float groundStickiness = 4.0f;
        
        private bool _isJumping = false;

        // Physics State
        private Vector3 _playerVelocity;
        private float _verticalVelocity;
        private MovementState _currentState;

        // Input State
        private Vector2 _moveInput;
        private bool _isSprintPressed;
        private bool _isCrouchPressed;
        private bool _jumpTriggered;

        // Action Tracking (Stamina Logic)
        private bool _wasSprintingOrJumping; // �nceki karede eylem yap�yor muydu?

        // Crouch Helpers
        private float _standingHeight;
        private float _crouchHeight = 1.0f;
        private Vector3 _standingCenter;
        private Vector3 _crouchCenter = new Vector3(0, 0.5f, 0);

        // Interface Implementation
        public MovementState CurrentState => _currentState;
        public Vector3 Velocity => _controller.velocity;
        public bool IsGrounded => _controller.isGrounded;
        public float CurrentSpeed => new Vector3(_controller.velocity.x, 0, _controller.velocity.z).magnitude;

        private void Awake()
        {
            _controller = GetComponent<CharacterController>();
            _weightSystem = GetComponent<WeightSystem>();
            _vitalitySystem = GetComponent<IVitalitySystem>();

            _standingHeight = _controller.height;
            _standingCenter = _controller.center;
        }

        private void Update()
        {
            HandleInput();
            HandleState();
            HandleStaminaConsumption(); // T�ketim mant��� buraya ta��nd�
            HandleMovement();
            HandleGravity();
        }

        private void HandleInput()
        {
            float h = Input.GetAxisRaw("Horizontal");
            float v = Input.GetAxisRaw("Vertical");
            _moveInput = new Vector2(h, v).normalized;

            _isSprintPressed = Input.GetKey(KeyCode.LeftShift);
            _isCrouchPressed = Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.C);

            if (Input.GetButtonDown("Jump") && _controller.isGrounded)
            {
                // GDD Sayfa 4: İki elli eşya taşırken zıplama YASAKTIR.
                if (isHoldingTwoHandedItem)
                {
                    Debug.LogWarning("İki elli eşya taşırken zıplayamazsın!");
                    // Burada metodu kesmiyoruz ki diğer inputlar (eğilme vs.) çalışmaya devam etsin, 
                    // sadece zıplama bloğunu atlıyoruz.
                }
                else
                {
                    // Ağırlık VE Stamina kontrolü
                    if (_weightSystem.CanJump() && _vitalitySystem.CanJump())
                    {
                        _jumpTriggered = true;
                    }
                }
            }
        }

        private void HandleState()
        {
            if (!_controller.isGrounded)
            {
                _currentState = MovementState.Air;
            }
            // YENİ MANTIK: Eğer eğilme tuşuna basıyorsak VEYA şu an zaten eğilmişsek ama üstümüz doluysa (kalkamıyorsak) zorunlu eğilmeye devam et!
            else if (_isCrouchPressed || (_currentState == MovementState.Crouch && !CanStandUp()))
            {
                _currentState = MovementState.Crouch;
                SetControllerHeight(_crouchHeight, _crouchCenter);
            }
            else
            {
                // Üstümüz boş ve tuşu bıraktık, artık ayağa kalkabiliriz
                SetControllerHeight(_standingHeight, _standingCenter);

                if (_moveInput.magnitude > 0.1f)
                {
                    bool weightAllowsSprint = _weightSystem.CanSprint();
                    bool staminaAllowsSprint = _vitalitySystem.CanSprint();

                    // Koşma şartları: Shift basılı + Ağırlık uygun + Stamina var
                    if (_isSprintPressed && weightAllowsSprint && staminaAllowsSprint)
                    {
                        _currentState = MovementState.Sprinting;
                    }
                    else
                    {
                        _currentState = MovementState.Walking;
                    }
                }
                else
                {
                    _currentState = MovementState.Idle;
                }
            }
        }
        private void HandleStaminaConsumption()
        {
            bool isPerformingAction = false;

            // 1. Koşuyorsak eylem yapıyoruz demektir
            if (_currentState == MovementState.Sprinting)
            {
                isPerformingAction = true;
                _vitalitySystem.ConsumeSprintFrame();
            }

            // 2. Havadaysak (Zıplıyorsak) hala eylem yapıyoruz demektir! 
            // Bu sayede havadayken stamina haksız yere dolmayacak.
            if (_isJumping || _jumpTriggered)
            {
                isPerformingAction = true;
            }

            // 3. Aksiyon Başlangıç/Bitiş Tespiti (Dynamic Exhaustion için)
            if (isPerformingAction && !_wasSprintingOrJumping)
            {
                _vitalitySystem.NotifyActionStart();
            }
            else if (!isPerformingAction && _wasSprintingOrJumping)
            {
                _vitalitySystem.NotifyActionEnd();
            }

            _wasSprintingOrJumping = isPerformingAction;
        }
        
        private void HandleMovement()
        {
            // 1. Hedef hızımızı direkt WeightSystem'in içindeki tablodan çekiyoruz
            float finalMaxSpeed = _weightSystem.GetSpeed(_currentState);
            float acceleration = _weightSystem.GetAcceleration();

            // 2. Eğer tuşa basmıyorsak hedef hızımız sıfır olsun
            if (_moveInput.magnitude < 0.1f) 
            {
                finalMaxSpeed = 0f;
            }

            Vector3 targetDirection = transform.right * _moveInput.x + transform.forward * _moveInput.y;
            Vector3 targetVelocity = targetDirection * finalMaxSpeed;

            // 3. Yerdeysek normal ivmelenme
            if (_controller.isGrounded)
            {
                float currentAccel = (_moveInput.magnitude > 0) ? acceleration : acceleration * 2.0f;
                _playerVelocity = Vector3.MoveTowards(_playerVelocity, targetVelocity, currentAccel * Time.deltaTime);
            }
            // 4. Havadayken yön değiştirme (Air Control) iznini SIFIRLIYORUZ (Havada kaymayı engeller, tok düşüş sağlar)
            else
            {
                float airControl = 0.2f; // Eskiden 2.0'dı, havada süzülmeyi engellemek için düşürdük
                _playerVelocity = Vector3.MoveTowards(_playerVelocity, targetVelocity, airControl * Time.deltaTime);
            }
        }
        
        private void HandleGravity()
        {
            if (_controller.isGrounded)
            {
                if (_verticalVelocity < 0) _verticalVelocity = -groundStickiness;

                // Yere değdiğimiz an zıplama eylemi biter
                _isJumping = false; 

                if (_jumpTriggered)
                {
                    // Zıplama yüksekliğini ağırlık bandından dinamik olarak çekiyoruz
                    float dynamicJumpHeight = _weightSystem.GetJumpHeight();
                    _verticalVelocity = Mathf.Sqrt(2 * gravity * dynamicJumpHeight);

                    _vitalitySystem.ConsumeJump(); // Sadece staminayı düşüyoruz
                    
                    _isJumping = true; // Zıplama aksiyonu başladı, havadayız
                    _jumpTriggered = false;
                }
            }
            else
            {
                _verticalVelocity -= gravity * Time.deltaTime;
            }

            Vector3 finalMove = _playerVelocity;
            finalMove.y = _verticalVelocity;

            _controller.Move(finalMove * Time.deltaTime);
        }

        private void SetControllerHeight(float targetHeight, Vector3 targetCenter)
        {
            _controller.height = targetHeight;
            _controller.center = targetCenter;
        }
        
        private bool CanStandUp()
        {
            // Karakterin kafasının biraz altından yukarıya doğru bir küre fırlatıyoruz (SphereCast)
            // Eğer bu küre tavana veya bir objeye çarparsa ayağa kalkması engellenecek.
            Vector3 rayOrigin = transform.position + Vector3.up * (_crouchHeight - 0.1f);
            float checkDistance = _standingHeight - _crouchHeight + 0.2f;
            
            // SphereCast true dönerse çarpışma vardır (! koyarak "çarpışma YOKSA true dön" diyoruz)
            return !Physics.SphereCast(rayOrigin, _controller.radius * 0.9f, Vector3.up, out RaycastHit hit, checkDistance);
        }
        
    }
}