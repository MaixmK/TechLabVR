using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

[RequireComponent(typeof(Rigidbody), typeof(BoxCollider))]
public class GravityDemo : MonoBehaviour
{
    public Collider landingSurface;
    public string Status { get; private set; } = "Falling under gravity";
    private Rigidbody body;
    private Vector3 releasePosition;
    private Quaternion releaseRotation;
    private bool landed;

    void Awake()
    {
        body = GetComponent<Rigidbody>();
        releasePosition = body.position;
        releaseRotation = body.rotation;
    }

    void Update()
    {
#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
        bool reset = Keyboard.current != null && Keyboard.current.gKey.wasPressedThisFrame;
#else
        bool reset = Input.GetKeyDown(KeyCode.G);
#endif
        if (reset) DropAgain();
    }

    public void DropAgain()
    {
        // Only the release is scripted. The fall and landing are handled by PhysX.
        body.position = releasePosition;
        body.rotation = releaseRotation;
        body.linearVelocity = Vector3.zero;
        body.angularVelocity = Vector3.zero;
        body.WakeUp();
        landed = false;
        Status = "Falling under gravity";
    }

    void OnCollisionEnter(Collision hit)
    {
        if (!landed && hit.collider == landingSurface)
        {
            landed = true;
            Status = "Workbench collision detected";
            Debug.Log("Gravity test: specimen landed on the workbench.");
        }
    }
}
