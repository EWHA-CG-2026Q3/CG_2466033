using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(CharacterController))]
public class Final_Walker : MonoBehaviour
{
    public Final_CameraTour tour;
    public Key toggleKey = Key.F;
    public float eyeHeight = 1.6f;
    public float walkSpeed = 2.5f;
    public float runMultiplier = 2f;
    public float acceleration = 8f;
    public float lookSensitivity = 0.1f;
    public float gravity = -9.8f;
    public float areaRadius = 45f;
    public float wadeHeight = -0.45f;

    CharacterController controller;
    Transform cam;
    Vector3 tourPosition, velocity;
    Quaternion tourRotation;
    float yaw, pitch, verticalSpeed;
    bool walking;

    void Start()
    {
        controller = GetComponent<CharacterController>();
        controller.enabled = false;
        cam = tour.transform;
        yaw = transform.eulerAngles.y;
    }

    void Update()
    {
        Keyboard kb = Keyboard.current;
        if (kb == null) return;
        if (kb[toggleKey].wasPressedThisFrame) SetWalking(!walking);
        if (!walking) return;

        Look(kb);
        Move(kb);
        cam.SetPositionAndRotation(transform.position + Vector3.up * eyeHeight, Quaternion.Euler(pitch, yaw, 0f));
    }

    public void SetWalking(bool on)
    {
        if (walking == on) return;
        walking = on;
        if (on)
        {
            tourPosition = cam.position;
            tourRotation = cam.rotation;
        }
        else cam.SetPositionAndRotation(tourPosition, tourRotation);
        tour.enabled = !on;
        controller.enabled = on;
        velocity = Vector3.zero;
        verticalSpeed = 0f;
        Cursor.lockState = on ? CursorLockMode.Locked : CursorLockMode.None;
    }

    void Look(Keyboard kb)
    {
        Mouse mouse = Mouse.current;
        if (mouse == null) return;
        if (kb.escapeKey.wasPressedThisFrame) Cursor.lockState = CursorLockMode.None;
        else if (mouse.leftButton.wasPressedThisFrame) Cursor.lockState = CursorLockMode.Locked;
        if (Cursor.lockState != CursorLockMode.Locked) return;

        Vector2 d = mouse.delta.ReadValue() * lookSensitivity;
        yaw += d.x;
        pitch = Mathf.Clamp(pitch - d.y, -80f, 80f);
    }

    void Move(Keyboard kb)
    {
        Vector3 input = Vector3.zero;
        if (kb.wKey.isPressed || kb.upArrowKey.isPressed) input.z += 1f;
        if (kb.sKey.isPressed || kb.downArrowKey.isPressed) input.z -= 1f;
        if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) input.x += 1f;
        if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) input.x -= 1f;

        float speed = walkSpeed * (kb.leftShiftKey.isPressed ? runMultiplier : 1f);
        Step(Quaternion.Euler(0f, yaw, 0f) * input.normalized * speed, Time.deltaTime);
    }

    void Step(Vector3 target, float dt)
    {
        velocity = Vector3.Lerp(velocity, target, 1f - Mathf.Exp(-acceleration * dt));

        Vector3 flat = transform.position;
        flat.y = 0f;
        if (flat.magnitude > areaRadius && Vector3.Dot(flat, velocity) > 0f)
            velocity = Vector3.ProjectOnPlane(velocity, flat.normalized);

        bool wading = transform.position.y <= wadeHeight + 0.01f;
        verticalSpeed = wading ? 0f : controller.isGrounded ? -1f : verticalSpeed + gravity * dt;
        controller.Move((velocity + Vector3.up * verticalSpeed) * dt);
        if (transform.position.y < wadeHeight) controller.Move(Vector3.up * (wadeHeight - transform.position.y));
    }
}
