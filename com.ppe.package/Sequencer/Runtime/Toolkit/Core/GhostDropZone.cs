using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

namespace InteractiveSequenceToolkit.Core
{
    [RequireComponent(typeof(Collider))]
    public class GhostDropZone : MonoBehaviour
    {
        [Header("Drop Target Settings")]
        [Tooltip("Unique identifier for this drop zone.")]
        public string dropZoneId = "zone_1";

        [Tooltip("Allowed interactable items that can be dropped/snapped into this zone.")]
        public List<InteractableItem> acceptedItems = new List<InteractableItem>();

        [Tooltip("Transform where the object will snap upon release. Defaults to this transform.")]
        public Transform snapTransform;

        [Header("Ghost Preview (Optional)")]
        [Tooltip("Ghost / Silhouette 3D object to show when holding a valid interactable item.")]
        public GameObject ghostVisualObject;

        [Tooltip("Optional transparent/ghost material to apply to renderers.")]
        public Material ghostMaterial;

        [Header("Snap Behavior")]
        [Tooltip("Automatically parent item to snap transform upon snap.")]
        public bool parentOnSnap = true;

        [Tooltip("Disable physics / gravity on item when snapped.")]
        public bool freezePhysicsOnSnap = true;

        [Header("Events")]
        public UnityEvent<InteractableItem> onItemEntered;
        public UnityEvent<InteractableItem> onItemExited;
        public UnityEvent<InteractableItem> onItemSnapped;

        private HashSet<InteractableItem> itemsInsideZone = new HashSet<InteractableItem>();
        private Dictionary<Renderer, Material[]> originalMaterials = new Dictionary<Renderer, Material[]>();

        void Awake()
        {
            Collider col = GetComponent<Collider>();
            if (col != null) col.isTrigger = true;

            if (snapTransform == null) snapTransform = transform;
            if (ghostVisualObject != null) ghostVisualObject.SetActive(false);
        }

        public bool AcceptsItem(InteractableItem item)
        {
            if (item == null) return false;
            if (acceptedItems.Count == 0) return true; // Accepts any item if list is empty
            if (acceptedItems.Contains(item)) return true;

            foreach (var acc in acceptedItems)
            {
                if (acc != null && !string.IsNullOrEmpty(acc.itemId) && acc.itemId.Equals(item.itemId, StringComparison.OrdinalIgnoreCase))
                    return true;
            }
            return false;
        }

        public bool IsItemInZone(InteractableItem item)
        {
            return itemsInsideZone.Contains(item);
        }

        public void ShowGhostPreview(bool show)
        {
            if (ghostVisualObject != null)
            {
                ghostVisualObject.SetActive(show);
                if (show && ghostMaterial != null)
                {
                    ApplyGhostMaterial(ghostVisualObject);
                }
            }
        }

        public bool TrySnapItem(InteractableItem item)
        {
            if (!AcceptsItem(item)) return false;

            if (snapTransform != null)
            {
                item.transform.position = snapTransform.position;
                item.transform.rotation = snapTransform.rotation;
            }

            if (parentOnSnap && snapTransform != null)
            {
                item.transform.SetParent(snapTransform);
            }

            if (freezePhysicsOnSnap)
            {
                Rigidbody rb = item.GetComponent<Rigidbody>();
                if (rb != null)
                {
                    rb.isKinematic = true;
                    rb.linearVelocity = Vector3.zero;
                    rb.angularVelocity = Vector3.zero;
                }
            }

            ShowGhostPreview(false);
            onItemSnapped?.Invoke(item);
            return true;
        }

        private void OnTriggerEnter(Collider other)
        {
            var item = other.GetComponentInParent<InteractableItem>();
            if (item != null && AcceptsItem(item))
            {
                itemsInsideZone.Add(item);
                onItemEntered?.Invoke(item);
            }
        }

        private void OnTriggerExit(Collider other)
        {
            var item = other.GetComponentInParent<InteractableItem>();
            if (item != null)
            {
                itemsInsideZone.Remove(item);
                onItemExited?.Invoke(item);
            }
        }

        private void ApplyGhostMaterial(GameObject target)
        {
            Renderer[] renderers = target.GetComponentsInChildren<Renderer>();
            foreach (var r in renderers)
            {
                if (!originalMaterials.ContainsKey(r))
                    originalMaterials[r] = r.materials;

                Material[] mats = new Material[r.materials.Length];
                for (int i = 0; i < mats.Length; i++) mats[i] = ghostMaterial;
                r.materials = mats;
            }
        }
    }
}
