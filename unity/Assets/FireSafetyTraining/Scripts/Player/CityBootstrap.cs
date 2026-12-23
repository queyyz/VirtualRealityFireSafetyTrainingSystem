using UnityEngine;

#if UNITY_EDITOR
using UnityEditor.SceneManagement;
#endif

[ExecuteAlways]
public sealed class CityBootstrap : MonoBehaviour
{
    [Header("Existing project assets")]
    [SerializeField] private GameObject roadPrefab;
    [SerializeField] private GameObject buildingPrefab;

    private void OnEnable()
    {
        EnsureCityExists();
    }

    [ContextMenu("Build City (only when empty)")]
    public void EnsureCityExists()
    {
        if (transform.childCount > 0 || roadPrefab == null || buildingPrefab == null) return;

        CreateRoad("Road North", new Vector3(0f, 0f, 18f), Quaternion.identity);
        CreateRoad("Road South", new Vector3(0f, 0f, -18f), Quaternion.identity);
        CreateRoad("Road East", new Vector3(18f, 0f, 0f), Quaternion.Euler(0f, 90f, 0f));
        CreateRoad("Road West", new Vector3(-18f, 0f, 0f), Quaternion.Euler(0f, 90f, 0f));

        Vector3[] positions =
        {
            new(-32, 0, -32), new(-32, 0, 32), new(32, 0, -32), new(32, 0, 32)
        };

        for (int i = 0; i < positions.Length; i++)
            CreateBuilding("Building " + (i + 1), positions[i], i == 0);

#if UNITY_EDITOR
        if (!Application.isPlaying)
            EditorSceneManager.MarkSceneDirty(gameObject.scene);
#endif
    }

    private void CreateRoad(string objectName, Vector3 position, Quaternion rotation)
    {
        var road = Instantiate(roadPrefab, position, rotation, transform);
        road.name = objectName;
    }

    private void CreateBuilding(string objectName, Vector3 position, bool hasOffice)
    {
        var building = Instantiate(buildingPrefab, position, Quaternion.identity, transform);
        building.name = objectName;
        if (hasOffice) CreateOffice(building.transform);
    }

    private static void CreateOffice(Transform building)
    {
        var office = new GameObject("Office Room - Building 1").transform;
        office.SetParent(building, false);
        office.localPosition = new Vector3(0f, 0.1f, 0f);

        CreatePart("Office Floor", office, new Vector3(0f, 0f, 0f), new Vector3(10f, 0.15f, 8f), new Color(0.45f, 0.42f, 0.36f));
        CreatePart("Office Back Wall", office, new Vector3(0f, 2f, 4f), new Vector3(10f, 4f, 0.2f), Color.white);
        CreatePart("Office Left Wall", office, new Vector3(-5f, 2f, 0f), new Vector3(0.2f, 4f, 8f), Color.white);
        CreatePart("Office Right Wall", office, new Vector3(5f, 2f, 0f), new Vector3(0.2f, 4f, 8f), Color.white);
        CreatePart("Desk", office, new Vector3(0f, 0.85f, 1f), new Vector3(3.2f, 0.2f, 1.4f), new Color(0.25f, 0.13f, 0.06f));
        CreatePart("Monitor", office, new Vector3(0f, 1.55f, 1f), new Vector3(1.3f, 0.8f, 0.12f), new Color(0.04f, 0.05f, 0.07f));
        CreatePart("Chair", office, new Vector3(0f, 0.5f, -1.3f), new Vector3(1.1f, 1f, 1.1f), new Color(0.08f, 0.14f, 0.2f));
    }

    private static void CreatePart(string objectName, Transform parent, Vector3 localPosition, Vector3 localScale, Color color)
    {
        var part = GameObject.CreatePrimitive(PrimitiveType.Cube);
        part.name = objectName;
        part.transform.SetParent(parent, false);
        part.transform.localPosition = localPosition;
        part.transform.localScale = localScale;
        part.GetComponent<Renderer>().sharedMaterial.color = color;
    }
}
