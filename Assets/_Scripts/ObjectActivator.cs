using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

public class ObjectActivator : MonoBehaviour
{
    public ItemController itemController;
    public UpgradeItemController upgradeItemController;
    public List<PlanetObject> objectsToActivate = new();
    [SerializeField] private int currentIndex = 0;
    [SerializeField] private ObjectPlaceRotator objectPlaceRotator;

    public int NextObjectIndex => currentIndex;

    private bool isDisplayed;

    public void ActivateNextObject()
    {
        if (objectsToActivate == null || objectPlaceRotator == null || currentIndex < 0 || currentIndex >= objectsToActivate.Count)
        {
            return;
        }

        PlanetObject planetObject = objectsToActivate[currentIndex];

        if (planetObject != null)
            objectPlaceRotator.AddToNeedToShowList(planetObject);

        currentIndex++;
    }

    public void ActivatePurchasedObject(int itemCount)
    {
        if (objectsToActivate == null)
        {
            currentIndex = 0;
            return;
        }

        int visibleCount = Mathf.Clamp(itemCount, 0, objectsToActivate.Count);

        for (int i = 0; i < visibleCount; i++)
        {
            PlanetObject planetObject = objectsToActivate[i];
            if (planetObject == null)
                continue;

            Animator animator = planetObject.GetComponent<Animator>();
            if (animator != null)
                animator.enabled = false;

            planetObject.gameObject.SetActive(true);
        }

        currentIndex = visibleCount;
    }

    public void PlanetObjectsToggle()
    {
        foreach (var obj in objectsToActivate)
        {
            obj.gameObject.SetActive(!isDisplayed);
        }
        isDisplayed = !isDisplayed;
    }

}