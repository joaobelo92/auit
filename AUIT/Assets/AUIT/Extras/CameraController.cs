using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

public class CameraController : MonoBehaviour
{   
    public float moveSpeed = 5.0f;
    public float mouseSensitivity = 2.0f;
    public float zoomSpeed = 2.0f;
    public float minZoomDistance = 2.0f;
    public float maxZoomDistance = 10.0f;

    private bool isRotating = false;

    // Input Manager scaled mouse deltas and scroll by a sensitivity of 0.1
    private const float MouseAxisScale = 0.1f;

    private static float Axis(KeyControl negative, KeyControl positive, KeyControl altNegative = null, KeyControl altPositive = null)
    {
        float value = 0f;
        if (negative.isPressed || (altNegative != null && altNegative.isPressed)) value -= 1f;
        if (positive.isPressed || (altPositive != null && altPositive.isPressed)) value += 1f;
        return value;
    }

    private void Update()
    {
        Keyboard keyboard = Keyboard.current;
        Mouse mouse = Mouse.current;
        if (keyboard == null || mouse == null)
            return;

        // Keyboard movement, same keys as the former Horizontal, Vertical and UpDown Input Manager axes
        float horizontalInput = Axis(keyboard.leftArrowKey, keyboard.rightArrowKey, keyboard.aKey, keyboard.dKey);
        float verticalInput = Axis(keyboard.downArrowKey, keyboard.upArrowKey, keyboard.sKey, keyboard.wKey);
        float upDownInput = Axis(keyboard.leftShiftKey, keyboard.spaceKey);

        // Calculate the desired movement direction based on camera rotation
        transform.Translate(
            new Vector3(
                horizontalInput,
                upDownInput,
                verticalInput
            )
            * moveSpeed
            * Time.deltaTime
        );

        // Check for mouse rotation button
        if (mouse.rightButton.wasPressedThisFrame)
        {
            isRotating = true;
        }
        else if (mouse.rightButton.wasReleasedThisFrame)
        {
            isRotating = false;
        }

        // Mouse rotation
        if (isRotating)
        {
            Vector2 mouseDelta = mouse.delta.ReadValue() * MouseAxisScale;
            float mouseX = mouseDelta.x * mouseSensitivity;
            float mouseY = mouseDelta.y * mouseSensitivity;

            Vector3 rotation = new Vector3(-mouseY, mouseX, 0.0f);
            transform.eulerAngles += rotation;
            transform.eulerAngles = new Vector3(transform.eulerAngles.x, transform.eulerAngles.y, 0.0f); // Prevent roll rotation
        }

        // Zooming
        float scrollWheelInput = mouse.scroll.ReadValue().y * MouseAxisScale;
        Vector3 zoom = transform.forward * scrollWheelInput * zoomSpeed;
        if (Vector3.Distance(transform.position, transform.position + zoom) >= minZoomDistance &&
            Vector3.Distance(transform.position, transform.position + zoom) <= maxZoomDistance)
        {
            transform.Translate(zoom, Space.World);
        }
    }
}
