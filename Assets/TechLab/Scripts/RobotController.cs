using UnityEngine;
using UnityEngine.SceneManagement;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

[RequireComponent(typeof(Rigidbody))]
public class RobotController : MonoBehaviour
{
    public float speed = 4f;
    public float verticalSpeed = 2.5f;
    public int requiredParts = 3;
    public GravityDemo gravityDemo;
    private Rigidbody body;
    private Vector3 startPosition, direction;
    private int parts;
    private bool finished;
    private string status = "Collect all parts, then reach the blue station.";

    void Awake()
    {
        body = GetComponent<Rigidbody>();
        startPosition = body.position;
    }

    void Update()
    {
        float x = 0, z = 0, y = 0;
        bool restart = false;
#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
        var k = Keyboard.current;
        if (k != null)
        {
            x = (k.dKey.isPressed || k.rightArrowKey.isPressed ? 1f : 0f) - (k.aKey.isPressed || k.leftArrowKey.isPressed ? 1f : 0f);
            z = (k.wKey.isPressed || k.upArrowKey.isPressed ? 1f : 0f) - (k.sKey.isPressed || k.downArrowKey.isPressed ? 1f : 0f);
            y = (k.spaceKey.isPressed ? 1f : 0f) - (k.leftShiftKey.isPressed ? 1f : 0f);
            restart = k.rKey.wasPressedThisFrame;
        }
#else
        x = (Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow) ? 1f : 0f) - (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow) ? 1f : 0f);
        z = (Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow) ? 1f : 0f) - (Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow) ? 1f : 0f);
        y = (Input.GetKey(KeyCode.Space) ? 1f : 0f) - (Input.GetKey(KeyCode.LeftShift) ? 1f : 0f);
        restart = Input.GetKeyDown(KeyCode.R);
#endif
        if (restart) { SceneManager.LoadScene(SceneManager.GetActiveScene().name); return; }
        Vector3 planar = Vector3.ClampMagnitude(new Vector3(x, 0, z), 1f) * speed;
        direction = new Vector3(planar.x, y * verticalSpeed, planar.z);
    }

    void FixedUpdate()
    {
        Vector3 velocity = finished ? Vector3.zero : direction;
        velocity.y = Mathf.Clamp(velocity.y, (0.35f - body.position.y) / Time.fixedDeltaTime,
            (3.2f - body.position.y) / Time.fixedDeltaTime);
        body.linearVelocity = velocity;
    }

    void OnCollisionEnter(Collision hit)
    {
        if (hit.gameObject.CompareTag("Obstacle"))
        {
            status = "Obstacle detected! Go around it.";
            Debug.Log("Collision: " + hit.gameObject.name);
        }
    }

    void OnTriggerEnter(Collider other)
    {
        if (finished) return;
        if (other.CompareTag("Collectible"))
        {
            parts++;
            other.gameObject.SetActive(false);
            status = "Component collected: " + parts + "/" + requiredParts;
            Debug.Log(status);
        }
        else if (other.CompareTag("Hazard"))
        {
            body.position = startPosition;
            body.linearVelocity = Vector3.zero;
            status = "Danger zone! Returned to start. Parts kept.";
            Debug.LogWarning(status);
        }
        else if (other.CompareTag("Finish"))
        {
            finished = parts >= requiredParts;
            status = finished ? "MISSION COMPLETE! Press R to restart." : "Collect all components first!";
            Debug.Log(status);
        }
    }

    void OnGUI()
    {
        float s = Mathf.Clamp(Screen.width / 1280f, 0.65f, 2f);
        Matrix4x4 previous = GUI.matrix;
        GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, new Vector3(s,s,1));
        GUI.Box(new Rect(16, 16, 460, 148), "TECHLAB | EQUIPMENT TEST AREA");
        GUI.Label(new Rect(30, 44, 400, 22), "Components: " + parts + " / " + requiredParts);
        GUI.Label(new Rect(30, 66, 400, 22), status);
        GUI.Label(new Rect(30, 92, 400, 24), "WASD / arrows | Space / Shift | R: restart");
        if (gravityDemo != null)
            GUI.Label(new Rect(30, 118, 430, 24), "G: drop test part | " + gravityDemo.Status);
        GUI.matrix = previous;
    }
}
