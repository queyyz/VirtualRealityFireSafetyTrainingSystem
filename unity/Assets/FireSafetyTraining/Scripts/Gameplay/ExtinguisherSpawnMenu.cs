using System.Collections;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace FireSafetyTraining
{
    /// <summary>
    /// Spawns an extinguisher prefab into the chosen hand when a menu button is pressed.
    /// Any extinguisher spawned earlier by this menu is destroyed first.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ExtinguisherSpawnMenu : MonoBehaviour
    {
        [System.Serializable]
        public sealed class Entry
        {
            public ExtinguisherType extinguisherType;
            public GameObject prefab;
        }

        [SerializeField] private Entry[] entries;
        [SerializeField] private XRInteractionManager interactionManager;
        [SerializeField] private XRBaseInteractor handInteractor;

        private GameObject currentExtinguisher;

        private void Awake()
        {
            if (interactionManager == null)
                interactionManager = FindFirstObjectByType<XRInteractionManager>();
        }

        /// <summary>Hook this to a UI button OnClick, passing the index in the entries list.</summary>
        public void SpawnByIndex(int index)
        {
            if (entries == null || index < 0 || index >= entries.Length)
            {
                Debug.LogError($"ExtinguisherSpawnMenu: invalid entry index {index}.", this);
                return;
            }

            Spawn(entries[index]);
        }

        public void SpawnByType(ExtinguisherType type)
        {
            if (entries != null)
            {
                foreach (Entry entry in entries)
                {
                    if (entry.extinguisherType == type)
                    {
                        Spawn(entry);
                        return;
                    }
                }
            }

            Debug.LogError($"ExtinguisherSpawnMenu: no entry for {type}.", this);
        }

        private void Spawn(Entry entry)
        {
            if (entry.prefab == null)
            {
                Debug.LogError($"ExtinguisherSpawnMenu: prefab not assigned for {entry.extinguisherType}.", this);
                return;
            }

            if (handInteractor == null || interactionManager == null)
            {
                Debug.LogError("ExtinguisherSpawnMenu: hand interactor or interaction manager is not assigned.", this);
                return;
            }

            if (!ValidatePrefab(entry))
                return;

            if (currentExtinguisher != null)
                Destroy(currentExtinguisher);

            Transform hand = handInteractor.transform;
            currentExtinguisher = Instantiate(entry.prefab, hand.position, hand.rotation);
            StartCoroutine(GrabNextFrame(currentExtinguisher));
        }

        private bool ValidatePrefab(Entry entry)
        {
            GameObject prefab = entry.prefab;
            ExtinguisherTypeTag tag = prefab.GetComponent<ExtinguisherTypeTag>();
            if (tag == null)
            {
                Debug.LogError($"ExtinguisherSpawnMenu: prefab '{prefab.name}' has no ExtinguisherTypeTag.", this);
                return false;
            }

            if (tag.Type != entry.extinguisherType)
            {
                Debug.LogError($"ExtinguisherSpawnMenu: prefab '{prefab.name}' tag is {tag.Type} but entry is {entry.extinguisherType}.", this);
                return false;
            }

            if (prefab.GetComponent<XRGrabInteractable>() == null || prefab.GetComponent<SprayController>() == null)
            {
                Debug.LogError($"ExtinguisherSpawnMenu: prefab '{prefab.name}' needs XRGrabInteractable and SprayController.", this);
                return false;
            }

            return true;
        }

        // Wait one frame so the new interactable registers with the interaction manager first.
        private IEnumerator GrabNextFrame(GameObject spawned)
        {
            yield return null;

            if (spawned == null)
                yield break;

            XRGrabInteractable grab = spawned.GetComponent<XRGrabInteractable>();
            if (grab != null && handInteractor != null && interactionManager != null)
                interactionManager.SelectEnter((IXRSelectInteractor)handInteractor, (IXRSelectInteractable)grab);
        }
    }
}