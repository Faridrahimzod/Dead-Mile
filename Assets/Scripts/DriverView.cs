using UnityEngine;

public class DriverView : MonoBehaviour
{
    public float speed = 12f;
    private Vector3 origin;

    private void Start() => origin = transform.position;

    private void Update()
    {
        float forward = Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow) ? 1f : 0f;
        if (Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow)) forward = -0.5f;
        float steer = (Input.GetKey(KeyCode.D) ? 1f : 0f) - (Input.GetKey(KeyCode.A) ? 1f : 0f);
        Vector3 position = transform.position + new Vector3(steer * 2f, 0, forward * speed) * Time.deltaTime;
        position.x = Mathf.Clamp(position.x, -2.7f, 2.7f);
        position.z = Mathf.Clamp(position.z, -10f, 720f);
        transform.position = Input.GetKey(KeyCode.R) ? origin : position;
    }

    private void OnGUI()
    {
        GUI.color = new Color(0.88f, 0.84f, 0.69f, 0.85f);
        GUI.Label(new Rect(24, 18, 400, 26), "D E A D   M I L E   /   THE QUIET ROAD");
        GUI.Label(new Rect(24, Screen.height - 32, 520, 24), "W / S — drive     A / D — steer     R — reset");
    }
}
