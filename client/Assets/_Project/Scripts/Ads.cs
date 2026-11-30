using System;
using UnityEngine;
#if UNITY_ANDROID || UNITY_IOS
using GoogleMobileAds.Api;
using GoogleMobileAds.Ump.Api;
#endif

namespace NeonShift.Client
{
    /// <summary>
    /// AdMob: consent (UMP) → initialize → interstitial between matches + rewarded hints.
    /// IDs below are Google's public TEST ids. Replace with your own from admob.google.com before release
    /// (and the App IDs in Assets/GoogleMobileAds/Resources/GoogleMobileAdsSettings via "Neon Shift/Setup Project").
    /// On desktop / editor every call is a no-op so the game plays exactly the same.
    /// </summary>
    public static class AdConfig
    {
        public const string AndroidAppId = "ca-app-pub-9099257017290699~8712318165";
        public const string IosAppId = "ca-app-pub-9099257017290699~3274665367";
#if UNITY_IOS
        public const string Interstitial = "ca-app-pub-9099257017290699/2039098608";
        public const string Rewarded = "ca-app-pub-9099257017290699/5587461370";
#else
        public const string Interstitial = "ca-app-pub-9099257017290699/8742293667";
        public const string Rewarded = "ca-app-pub-9099257017290699/5890713702";
#endif
        /// <summary>Show an interstitial at most once every N finished matches...</summary>
        public const int MatchesPerInterstitial = 3;
        /// <summary>...and never during a player's first matches, so new players get hooked before they see an ad.</summary>
        public const int GraceMatches = 5;
    }

    public sealed class Ads : MonoBehaviour
    {
        public static Ads I { get; private set; }
        public bool Ready { get; private set; }
        public bool RewardedAvailable =>
#if UNITY_ANDROID || UNITY_IOS
            _rewarded != null && _rewarded.CanShowAd();
#else
            false;
#endif

        int _matchesSinceAd;

#if UNITY_ANDROID || UNITY_IOS
        InterstitialAd _interstitial;
        RewardedAd _rewarded;
#endif

        void Awake()
        {
            if (I != null) { Destroy(gameObject); return; }
            I = this;
            DontDestroyOnLoad(gameObject);
        }

        void Start()
        {
#if UNITY_ANDROID || UNITY_IOS
            if (Application.isEditor) return;
            // 1) consent (GDPR/UK) – shows Google's form only where required
            var request = new ConsentRequestParameters();
            ConsentInformation.Update(request, updateError =>
            {
                if (updateError != null) Debug.LogWarning("[Ads] consent update: " + updateError.Message);
                ConsentForm.LoadAndShowConsentFormIfRequired(formError =>
                {
                    if (formError != null) Debug.LogWarning("[Ads] consent form: " + formError.Message);
                    if (ConsentInformation.CanRequestAds()) InitAds();
                });
            });
#endif
        }

#if UNITY_ANDROID || UNITY_IOS
        void InitAds()
        {
            if (Ready) return;
            MobileAds.RaiseAdEventsOnUnityMainThread = true;
            MobileAds.Initialize(_ =>
            {
                Ready = true;
                LoadInterstitial();
                LoadRewarded();
            });
        }

        void LoadInterstitial()
        {
            _interstitial?.Destroy();
            InterstitialAd.Load(AdConfig.Interstitial, new AdRequest(), (ad, error) =>
            {
                if (error != null || ad == null) { Debug.LogWarning("[Ads] interstitial: " + error); return; }
                _interstitial = ad;
                ad.OnAdFullScreenContentClosed += LoadInterstitial;
                ad.OnAdFullScreenContentFailed += _ => LoadInterstitial();
            });
        }

        void LoadRewarded()
        {
            _rewarded?.Destroy();
            RewardedAd.Load(AdConfig.Rewarded, new AdRequest(), (ad, error) =>
            {
                if (error != null || ad == null) { Debug.LogWarning("[Ads] rewarded: " + error); return; }
                _rewarded = ad;
                ad.OnAdFullScreenContentClosed += LoadRewarded;
                ad.OnAdFullScreenContentFailed += _ => LoadRewarded();
            });
        }
#endif

        /// <summary>Call when a match ends. Shows an interstitial every few matches, never after a loss or in the grace period.</summary>
        public void OnMatchFinished(bool win)
        {
            _matchesSinceAd++;
            if (_matchesSinceAd < AdConfig.MatchesPerInterstitial) return;
            if (!win || Progress.MatchesPlayed <= AdConfig.GraceMatches) return;   // keep the count, show it after a win
#if UNITY_ANDROID || UNITY_IOS
            if (_interstitial != null && _interstitial.CanShowAd())
            {
                _matchesSinceAd = 0;
                _interstitial.Show();
            }
#endif
        }

        /// <summary>Shows a rewarded ad; onReward runs only if the player watched it.</summary>
        public void ShowRewarded(Action onReward)
        {
#if UNITY_ANDROID || UNITY_IOS
            if (_rewarded != null && _rewarded.CanShowAd())
            {
                _rewarded.Show(_ => onReward?.Invoke());
                return;
            }
#endif
            onReward?.Invoke(); // no ad available (desktop, offline, no fill): don't punish the player
        }
    }
}
