using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>Prototype earthquake loop. Press Q to trigger a new earthquake.</summary>
public sealed class EarthquakeManager : MonoBehaviour
{
    [SerializeField] private float duration = 9f;
    [SerializeField] private float intensity = 0.35f;

    private readonly List<Transform> buildings = new();
    private readonly Dictionary<Transform, Pose> originalPoses = new();
    private Camera playerCamera;
    private bool isShaking;
    private string status = "Press Q to trigger an earthquake";

    private void Start()
    {
        foreach (Transform child in transform)
        {
            if (!child.name.StartsWith("Building")) continue;
            buildings.Add(child);
            originalPoses[child] = new Pose(child.localPosition, child.localRotation);
        }
        playerCamera = Camera.main;
    }

    private void Update()
    {
        if (Input.GetKeyDown(KeyCode.Q) && !isShaking) StartCoroutine(ShakeRoutine());
    }

    private IEnumerator ShakeRoutine()
    {
        isShaking = true;
        status = "EARTHQUAKE! Find a safe place";
        float elapsed = 0f;
        Vector3 cameraStart = playerCamera != null ? playerCamera.transform.localPosition : Vector3.zero;
        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float force = intensity * Mathf.Clamp01(1f - elapsed / duration + 0.25f);
            foreach (Transform building in buildings)
            {
                Pose start = originalPoses[building];
                building.localPosition = start.position + Random.insideUnitSphere * force * 0.12f;
                building.localRotation = start.rotation * Quaternion.Euler(Random.Range(-1f, 1f) * force * 12f, 0f, Random.Range(-1f, 1f) * force * 12f);
            }
            if (playerCamera != null) playerCamera.transform.localPosition = cameraStart + Random.insideUnitSphere * force * 0.18f;
            yield return null;
        }
        foreach (Transform building in buildings)
        {
            Pose start = originalPoses[building];
            building.localPosition = start.position;
            building.localRotation = start.rotation;
        }
        if (playerCamera != null) playerCamera.transform.localPosition = cameraStart;
        status = "Earthquake ended. Press Q to run again";
        isShaking = false;
    }

    private void OnGUI()
    {
        GUI.Box(new Rect(18, 18, 360, 80), "EARTHQUAKE SIMULATOR — PROTOTYPE");
        GUI.Label(new Rect(32, 48, 330, 25), status);
        GUI.Label(new Rect(32, 70, 330, 25), "Move: WASD | Run: Shift | Jump: Space | Trigger: Q");
    }
}
