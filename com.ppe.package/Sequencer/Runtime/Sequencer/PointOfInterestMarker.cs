using UnityEngine;

namespace PotRedressing
{
    public class PointOfInterestMarker : MonoBehaviour
    {
        [Header("Marker Settings")]
        public Color arrowColor = new Color(1f, 0.85f, 0.1f, 0.85f);
        public float heightOffset = 1.2f;
        public float bobSpeed = 2.5f;
        public float bobHeight = 0.15f;
        public float pulseSpeed = 3f;
        public float baseScale = 0.6f;

        private GameObject arrowObject;
        private Vector3 initialLocalPos;

        private void Awake()
        {
            FindExistingArrow();
        }

        private void OnEnable()
        {
            if (arrowObject != null)
                arrowObject.SetActive(true);
        }

        private void OnDisable()
        {
            if (arrowObject != null)
                arrowObject.SetActive(false);
        }

        private void FindExistingArrow()
        {
            if (arrowObject != null) return;

            Transform child = transform.Find("POI_Arrow_Visual");
            if (child != null)
            {
                arrowObject = child.gameObject;
                initialLocalPos = arrowObject.transform.localPosition;
            }
        }

        private void Update()
        {
            if (arrowObject == null) return;

            float newY = initialLocalPos.y + Mathf.Sin(Time.time * bobSpeed) * bobHeight;
            arrowObject.transform.localPosition = new Vector3(initialLocalPos.x, newY, initialLocalPos.z);

            arrowObject.transform.Rotate(Vector3.up, 60f * Time.deltaTime, Space.Self);

            float scaleMod = 1f + Mathf.Sin(Time.time * pulseSpeed) * 0.12f;
            arrowObject.transform.localScale = Vector3.one * (baseScale * scaleMod);
        }

        public void SetVisible(bool visible)
        {
            if (arrowObject != null)
                arrowObject.SetActive(visible);
        }
    }
}
