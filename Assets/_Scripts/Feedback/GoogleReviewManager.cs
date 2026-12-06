using System.Collections.Generic;
using UnityEngine;
using Firebase.Analytics;

#if UNITY_ANDROID && !UNITY_EDITOR
using System.Collections;
using Google.Play.Review;
#endif

public class GoogleReviewManager : MonoBehaviour
{
#if UNITY_ANDROID && !UNITY_EDITOR
    private ReviewManager _reviewManager;
    private PlayReviewInfo _playReviewInfo;
#endif

    private void OnEnable()
    {
        FirebaseAnalytics.LogEvent(name: "open_reviewWindow");
    }

#if UNITY_ANDROID && !UNITY_EDITOR
    IEnumerator RequestReviews()
    {
        _reviewManager = new ReviewManager();

        var requestFlowOperation = _reviewManager.RequestReviewFlow();
        yield return requestFlowOperation;

        if (requestFlowOperation.Error != ReviewErrorCode.NoError)
        {
            yield break;
        }

        _playReviewInfo = requestFlowOperation.GetResult();

        var launchFlowOperation = _reviewManager.LaunchReviewFlow(_playReviewInfo);
        yield return launchFlowOperation;
        _playReviewInfo = null;
        if (launchFlowOperation.Error != ReviewErrorCode.NoError)
        {          
            yield break;
        }
    }

#endif

    public void GetReviewOnGooglePlay()
    {
#if UNITY_ANDROID && !UNITY_EDITOR
        StartCoroutine(RequestReviews());
        FirebaseAnalytics.LogEvent(name: "open_googleReview");
#elif UNITY_IOS && !UNITY_EDITOR
        UnityEngine.iOS.Device.RequestStoreReview();
#endif
    }
}
