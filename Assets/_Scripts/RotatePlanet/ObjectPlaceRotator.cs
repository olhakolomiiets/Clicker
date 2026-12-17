using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class ObjectPlaceRotator : MonoBehaviour
{
    public Transform cameraTransform;
    private DragRotateGPT dragRotateGPT;
    [SerializeField] private List<PlanetObject> needToShowList = new();
    public bool isRotating = false;
    private int _activeAppearances;
    private readonly List<PlanetObject> _purchaseVisuals = new();
    internal bool IsProcessingPurchase
    {
        get
        {
            if (isRotating || needToShowList.Count > 0 || _activeAppearances > 0)
                return true;

            for (int i = 0; i < _purchaseVisuals.Count; i++)
            {
                if (_purchaseVisuals[i] != null && _purchaseVisuals[i].IsPurchaseEffectPlaying)
                    return true;
            }
            return false;
        }
    }
    [SerializeField] private UIController _uiController;

    [Header("Flat world (plane instead of sphere)")]
    [Tooltip("Plane mode: show the whole plane in the showcase pose instead of turning the object to the camera")]
    [SerializeField] private bool flatMode = false;
    [Tooltip("Plane Rotation while new objects appear (copy Rotation from the Transform inspector)")]
    [SerializeField] private Vector3 flatShowcaseEuler = Vector3.zero;
    [Tooltip("Plane normal in the model's local space (usually Y)")]
    [SerializeField] private Vector3 flatLocalNormal = Vector3.up;
    [Tooltip("Spin the plane around its normal so the new object is on the side nearest the camera")]
    [SerializeField] private bool flatTurnObjectToCamera = true;
    [Tooltip("Camera move duration (zoom out to startCamPos and back), seconds")]
    [SerializeField] private float flatCameraMoveDuration = 0.7f;

    [Tooltip("Child marker: local Y must point perpendicular to the actual planet surface.")]
    [SerializeField] private Transform flatRotationAxis;

    [Header("Flat purchase showcase")]
    [SerializeField, Range(0f, 45f)] private float flatPurchaseTilt = 15f;
    [SerializeField, Range(0f, 0.8f)] private float flatPurchaseZoom = 0.25f;
    [SerializeField, Range(0f, 1f)] private float flatObjectFocus = 1f;
    [SerializeField, Min(0f)] private float flatRotationDuration = 1f;
    [SerializeField, Min(0f)] private float flatShowcaseHold = 1f;
    [SerializeField, Min(0f)] private float flatCameraReturnDuration = 0.7f;

    internal bool IsFlatMode => flatMode;

    internal Vector3 FlatWorldNormal => transform.rotation * GetFlatLocalNormal();

    private Vector3 GetFlatLocalNormal()
    {
        if (flatRotationAxis != null && flatRotationAxis.IsChildOf(transform))
            return (Quaternion.Inverse(transform.rotation) * flatRotationAxis.up).normalized;
        return flatLocalNormal.sqrMagnitude > 0.000001f ? flatLocalNormal.normalized : Vector3.up;
    }

    private void Start()
    {
        dragRotateGPT = GetComponent<DragRotateGPT>();
    }

    public void AddToNeedToShowList(PlanetObject planetObject)
    {
        needToShowList.Add(planetObject);

        if (!isRotating)
        {
            StartRotatingObjects();
        }
    }

    // Public method to rotate all objects in the list continuously
    public void StartRotatingObjects()
    {
        if (!isRotating && needToShowList.Count > 0)
        {
            dragRotateGPT.enabled = false;
            StartCoroutine(RotateObjects(() =>
            {
                isRotating = false; // Reset the flag after the rotation is complete

                if (!_uiController.isDisplayed)
                    dragRotateGPT.enabled = true;
            }));
        }
    }

    private IEnumerator RotateObjects(Action rotationCompleteCallback)
    {
        isRotating = true;

        // Flat world: zoom out to show the whole plane, return the camera afterwards
        // (only if the camera is closer than max zoom-out, e.g. not when the shop already moved it further away)
        Vector3 savedCamPos = Vector3.zero;
        bool cameraMoved = false;
        if (flatMode)
        {
            Vector3 zoomOutPos = GetFlatCameraPos();
            savedCamPos = CameraToMove.position;
            float currentDist = (savedCamPos - transform.position).magnitude;
            float zoomOutDist = (zoomOutPos - transform.position).magnitude;
            if (currentDist < zoomOutDist - 0.1f)
            {
                cameraMoved = true;
                yield return StartCoroutine(MoveCamera(zoomOutPos));
            }
        }

        while (needToShowList.Count > 0)
        {
            PlanetObject currentObject = needToShowList[0];
            needToShowList.RemoveAt(0);

            if (currentObject != null)
            {
                // Rotate towards the current object's rotation
                yield return StartCoroutine(RotateToTargetRotation(currentObject.transform));
            }
        }

        if (cameraMoved)
            yield return StartCoroutine(MoveCamera(savedCamPos));

        rotationCompleteCallback?.Invoke(); // Invoke the callback when the rotation is complete
        Debug.Log("All rotations completed!");
    }

    public void RotateToTarget(Transform targetObjectTransform)
    {
        StartCoroutine(RotateToTargetRotation(targetObjectTransform));
    }

    private IEnumerator RotateToTargetRotation(Transform targetObjectTransform)
    {
        _activeAppearances++;
        try
        {
            var cameraTransformPositionWithCorrect = cameraTransform.position + Vector3.up * 120f;

            Vector3 a = cameraTransformPositionWithCorrect - transform.position;
            Vector3 b = targetObjectTransform.position - transform.position;

            // Calculate the rotation needed to align vector b with vector a
            Quaternion targetRotation = flatMode
                ? GetFlatTargetRotation(targetObjectTransform)
                : Quaternion.FromToRotation(b, a) * transform.rotation;

            // Add degrees rotation on the axises
            targetRotation *= Quaternion.Euler(0f, 0f, 0f);

            Transform cam = flatMode ? CameraToMove : null;
            Vector3 cameraStart = cam != null ? cam.position : Vector3.zero;
            Vector3 cameraEnd = cameraStart;
            if (flatMode && cam != null)
            {
                Vector3 localOffset = Quaternion.Inverse(transform.rotation) *
                    (targetObjectTransform.position - transform.position);
                Vector3 targetPosition = transform.position + targetRotation * localOffset;
                Vector3 focusOffset = Vector3.ProjectOnPlane(targetPosition - transform.position, cam.forward);
                cameraEnd = Vector3.Lerp(cameraStart, transform.position, flatPurchaseZoom)
                    + focusOffset * flatObjectFocus;
            }
            float duration = flatMode ? flatRotationDuration : 1f;
            float elapsed = 0f;
            Quaternion initialRotation = transform.rotation;

            while (elapsed < duration)
            {
                float interpolationFactor = Mathf.Clamp01(elapsed / duration);
                transform.rotation = flatMode
                    ? Quaternion.Slerp(initialRotation, targetRotation, Mathf.SmoothStep(0f, 1f, interpolationFactor))
                    : Quaternion.Slerp(transform.rotation, targetRotation, interpolationFactor);

                if (cam != null)
                    cam.position = Vector3.Lerp(cameraStart, cameraEnd, Mathf.SmoothStep(0f, 1f, interpolationFactor));
                elapsed += Time.deltaTime;
                yield return null;
            }

            transform.rotation = targetRotation;
            if (cam != null) cam.position = cameraEnd;

            targetObjectTransform.gameObject.SetActive(true);
            PlanetObject planetObject = targetObjectTransform.GetComponent<PlanetObject>();
            planetObject.MakeSFX();
            for (int i = _purchaseVisuals.Count - 1; i >= 0; i--)
            {
                if (_purchaseVisuals[i] == null || !_purchaseVisuals[i].IsPurchaseEffectPlaying)
                    _purchaseVisuals.RemoveAt(i);
            }
            if (!_purchaseVisuals.Contains(planetObject))
                _purchaseVisuals.Add(planetObject);

            yield return new WaitForSecondsRealtime(flatMode ? flatShowcaseHold : 1f);
            if (cam != null)
                yield return StartCoroutine(MoveCamera(cameraStart, flatCameraReturnDuration));

            Debug.Log("Rotation completed!");
        }
        finally
        {
            _activeAppearances--;
        }
    }

    // Flat world: put the plane into the showcase pose (flatShowcaseEuler) and, optionally,
    // spin it around its own normal so the object ends up on the side nearest the camera.
    private Quaternion GetFlatTargetRotation(Transform targetObjectTransform)
    {
        Quaternion showcase = Quaternion.Euler(flatShowcaseEuler);
        if (transform.parent != null)
            showcase = transform.parent.rotation * showcase;



        Vector3 normal = showcase * GetFlatLocalNormal();

        // Object direction from the plane center as it will be in the showcase pose
        Vector3 localDir = Quaternion.Inverse(transform.rotation) * (targetObjectTransform.position - transform.position);
        Vector3 objectOnPlane = Vector3.ProjectOnPlane(showcase * localDir, normal);
        Vector3 cameraOnPlane = Vector3.ProjectOnPlane(CameraToMove.position - transform.position, normal);

        // Object is near the center or camera is right above the plane: no spin needed
        Quaternion result = showcase;
        if (flatTurnObjectToCamera && objectOnPlane.sqrMagnitude >= 0.0001f && cameraOnPlane.sqrMagnitude >= 0.0001f)
        {
            float angle = Vector3.SignedAngle(objectOnPlane, cameraOnPlane, normal);
            result = Quaternion.AngleAxis(angle, normal) * showcase;
        }

        // Tilt the surface normal toward the camera, without introducing roll.
        Vector3 view = (CameraToMove.position - transform.position).normalized;
        if (Vector3.Dot(normal, view) < 0f) normal = -normal;
        Vector3 tiltedNormal = Vector3.RotateTowards(normal, view,
            flatPurchaseTilt * Mathf.Deg2Rad, 0f);
        return Quaternion.FromToRotation(normal, tiltedNormal) * result;
    }

    private Transform CameraToMove =>
        dragRotateGPT != null && dragRotateGPT.targetCamera != null ? dragRotateGPT.targetCamera.transform : cameraTransform;

    // Max zoom-out camera position (zoomParam = 0)
    private Vector3 GetFlatCameraPos() =>
        dragRotateGPT != null ? dragRotateGPT.startCamPos : CameraToMove.position;

    private IEnumerator MoveCamera(Vector3 to) => MoveCamera(to, flatCameraMoveDuration);

    private IEnumerator MoveCamera(Vector3 to, float duration)
    {
        Transform cam = CameraToMove;
        Vector3 from = cam.position;
        float elapsed = 0f;

        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            cam.position = Vector3.Lerp(from, to, Mathf.SmoothStep(0f, 1f, elapsed / duration));
            yield return null;
        }

        cam.position = to;
    }
}