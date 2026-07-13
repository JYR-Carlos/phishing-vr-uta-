using TMPro;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace PhishingVR.E3
{
    /// <summary>
    /// Flujo de entrada del escenario E3:
    ///   1. El usuario debe agarrar el teléfono (XRGrabInteractable).
    ///   2. Con el teléfono en la mano, debe sentarse en el sofá
    ///      (la cabeza entra en la zona de asiento).
    ///   3. Recién ahí se enciende la pantalla del teléfono y el
    ///      entrenamiento anti-smishing puede continuar.
    /// El teléfono flota (sin gravedad) hasta el primer agarre; al soltarlo
    /// después de eso, cae con física normal.
    /// </summary>
    public class E3TrainingFlow : MonoBehaviour
    {
        public enum Phase { WaitPhoneGrab, WaitSit, Training }

        [Header("Referencias (las conecta E3FlowSetup)")]
        public XRGrabInteractable phone;
        public Collider sitZone;          // trigger sobre el asiento del sofá
        public GameObject phoneScreen;    // Phone Canvas: apagado hasta sentarse
        public TextMeshProUGUI hintText;  // cartel de instrucciones

        [Header("Ajustes")]
        [Tooltip("Segundos que la cabeza debe permanecer en la zona para contar como sentado.")]
        public float sitConfirmSeconds = 0.75f;

        public Phase CurrentPhase { get; private set; } = Phase.WaitPhoneGrab;

        Transform _head;
        Rigidbody _phoneRb;
        float _sitTimer;

        void Start()
        {
            _head = Camera.main != null ? Camera.main.transform : null;
            if (phone != null) _phoneRb = phone.GetComponent<Rigidbody>();

            // El teléfono empieza flotando: sin gravedad, cinemático.
            if (_phoneRb != null)
            {
                _phoneRb.useGravity = false;
                _phoneRb.isKinematic = true;
            }

            if (phoneScreen != null) phoneScreen.SetActive(false);
            SetHint("Toma el teléfono del pedestal");
        }

        void OnEnable()
        {
            if (phone != null)
            {
                phone.selectEntered.AddListener(OnPhoneGrabbed);
                phone.selectExited.AddListener(OnPhoneReleased);
            }
        }

        void OnDisable()
        {
            if (phone != null)
            {
                phone.selectEntered.RemoveListener(OnPhoneGrabbed);
                phone.selectExited.RemoveListener(OnPhoneReleased);
            }
        }

        void OnPhoneGrabbed(SelectEnterEventArgs _)
        {
            if (CurrentPhase == Phase.WaitPhoneGrab)
            {
                CurrentPhase = Phase.WaitSit;
                SetHint("Ahora siéntate en el sofá");
            }
        }

        void OnPhoneReleased(SelectExitEventArgs _)
        {
            // Después del primer agarre el teléfono obedece a la física normal
            // (forceGravityOnDetach ya lo deja caer; esto asegura el estado).
            if (_phoneRb != null)
            {
                _phoneRb.isKinematic = false;
                _phoneRb.useGravity = true;
            }

            if (CurrentPhase == Phase.WaitSit)
                SetHint("Recoge el teléfono y siéntate en el sofá");
        }

        void Update()
        {
            if (CurrentPhase != Phase.WaitSit || _head == null || sitZone == null)
                return;

            bool holdingPhone = phone != null && phone.isSelected;
            bool headInZone = sitZone.bounds.Contains(_head.position);

            if (holdingPhone && headInZone)
            {
                _sitTimer += Time.deltaTime;
                if (_sitTimer >= sitConfirmSeconds)
                    BeginTraining();
            }
            else
            {
                _sitTimer = 0f;
                if (holdingPhone)
                    SetHint("Ahora siéntate en el sofá");
            }
        }

        void BeginTraining()
        {
            CurrentPhase = Phase.Training;
            if (phoneScreen != null) phoneScreen.SetActive(true);
            SetHint(string.Empty);
            Debug.Log("[E3TrainingFlow] Usuario sentado con el teléfono: comienza el entrenamiento.");

            // TODO: cuando el "software" del teléfono esté listo, invocar aquí
            // E3Manager.Activate() / mostrar el SMS con E3UIController.
        }

        void SetHint(string message)
        {
            if (hintText == null) return;
            hintText.text = message;
            var canvas = hintText.canvas;
            if (canvas != null) canvas.gameObject.SetActive(!string.IsNullOrEmpty(message));
        }
    }
}
