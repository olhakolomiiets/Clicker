using UnityEngine;

public class AppStoreReviewManager : MonoBehaviour
{
    public void RequestReview()
    {
#if UNITY_IOS && !UNITY_EDITOR
        UnityEngine.iOS.Device.RequestStoreReview();
#endif
    }
}