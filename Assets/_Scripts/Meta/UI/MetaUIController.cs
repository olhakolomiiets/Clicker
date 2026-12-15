using DG.Tweening;
using Exoa.Cameras;
using System;
using System.Collections;
using System.Net.NetworkInformation;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;
using PlanetBuilder.Messages;
using TMPro;
using System.Collections.Generic;
using Lean.Localization;

public class MetaUIController : MonoBehaviour
{
    [SerializeField] private GameObject _backgroundImage;

    [Header("Shop Panel")]
    [SerializeField] private RectTransform _toggleButton;
    [SerializeField] private RectTransform _shopPanel;
    [SerializeField] private float _panelTopPosY, _panelMiddlePosY;
    [SerializeField] private float _tweenDuration;

    [Header("Creation")]
    [SerializeField] private RectTransform _variantItemsParent;
    [SerializeField] private Button _variantButton;
    public GameObject ToggleButtonGameObject
    {
        get
        {
            if (_toggleButton == null)
                return null;

            Button toggleButton = _toggleButton.GetComponent<Button>();

            if (toggleButton == null)
                toggleButton = _toggleButton.GetComponentInChildren<Button>(true);

            return toggleButton != null ? toggleButton.gameObject : _toggleButton.gameObject;
        }
    }
    public GameObject VariantTabButtonGameObject => _variantButton != null ? _variantButton.gameObject : null;
    public GameObject UpgradeTabButtonGameObject => _upgradeButton != null ? _upgradeButton.gameObject : null;
    public GameObject ShopButtonTarget => _shopButton != null ? _shopButton.gameObject : null;

    [Header("Upgrade")]
    [SerializeField] private RectTransform _upgradeItemsParent;
    [SerializeField] private Button _upgradeButton;

    [Header("Shop")]
    [SerializeField] private RectTransform _shopItemsParent;
    [SerializeField] private Button _shopButton;

    [Header("Planet Levels")]
    [SerializeField] private RectTransform _menuArrow;
    [SerializeField] private GameObject _bg;
    [SerializeField] private RectTransform _levelsPanel;
    [SerializeField] private float _levelsPanelTopPosX, _levelsPanelMiddlePosX;

    [HideInInspector] public bool isDisplayed;
    [HideInInspector] public bool isLevelsDisplayed;

    [SerializeField] private GameObject _planet;

    [Header("Planet Zoom")]
    [SerializeField] private DragRotateGPT _planetRotator;
    [SerializeField] private float zoomDuration;

    private MetaObjectPlaceRotator _objectPlaceRotator;
    private int _currentShopTabIndex = -1;

    [Header("Currency Exchange")]
    [SerializeField] private MetaPlanetMode _exchangeMode;
    [SerializeField] private GameObject _exchangePanel;
    [SerializeField] private TMP_Dropdown _exchangePlanetDropdown;
    [SerializeField] private TMP_Text _exchangePlanetBalanceText;
    [SerializeField] private TMP_Text _exchangeDiamondPriceText;
    [SerializeField] private Button _exchangeDecreaseButton;
    [SerializeField] private Button _exchangeIncreaseButton;
    [SerializeField] private TMP_Text _exchangeDiamondsAmountText;
    [SerializeField] private TMP_Text _exchangeTotalCostText;
    [SerializeField] private TMP_Text _exchangeStatusText;
    [SerializeField] private Button _exchangeButton;
    [SerializeField] private TMP_Text _exchangeAvailableDiamondsText;
    [SerializeField] private Button _exchangeMaxButton;
    [Header("Exchange Currency Icons")]
    [SerializeField] private MetaPlanetCurrencyExchange _exchangeCurrencyController;
    [SerializeField] private Image _exchangeDiamondPriceCurrencyIcon;
    [SerializeField] private Image _exchangeBalanceCurrencyIcon;
    [SerializeField] private Image _exchangeTotalCostCurrencyIcon;
    [SerializeField] private Image _exchangePlanetBalanceCurrencyIcon;

    private readonly List<int> _exchangePlanetIds = new();
    private bool _exchangeRotationWasEnabled;
    private int _exchangeDiamondsAmount = 1;


    public bool IsUpgradeTabOpen => isDisplayed && _currentShopTabIndex == 1;

    public event Action OnStorePanelDisplayed;

    private void OnEnable()
    {
        if (_exchangeDecreaseButton != null)
            _exchangeDecreaseButton.onClick.AddListener(DecreaseExchangeAmount);

        if (_exchangeIncreaseButton != null)
            _exchangeIncreaseButton.onClick.AddListener(IncreaseExchangeAmount);

        if (_exchangeMaxButton != null)
            _exchangeMaxButton.onClick.AddListener(SetMaximumExchangeAmount);
    }

    private void Start()
    {
        _planetRotator = _planet.GetComponent<DragRotateGPT>();
        _objectPlaceRotator = _planet.GetComponent<MetaObjectPlaceRotator>();
    }

    private void OnDisable()
    {
        if (_exchangeDecreaseButton != null)
            _exchangeDecreaseButton.onClick.RemoveListener(DecreaseExchangeAmount);

        if (_exchangeIncreaseButton != null)
            _exchangeIncreaseButton.onClick.RemoveListener(IncreaseExchangeAmount);

        if (_exchangeMaxButton != null)
            _exchangeMaxButton.onClick.RemoveListener(SetMaximumExchangeAmount);

        CloseExchangePanel();
        SetShopOpen(false);
    }

    public void OpenShop()
    {
        if (_exchangePanel != null && _exchangePanel.activeSelf)
            return;

        if (isDisplayed)
        {
            ShopsToggle(2);
        }
        else
        {
            _planetRotator.SaveAndZoomToMax(zoomDuration);

            if (_backgroundImage != null)
            {
                StartCoroutine(SmoothScaleBackground(0.93f));
            }

            _shopPanel.DOAnchorPosY(_panelTopPosY, _tweenDuration);
            _toggleButton.DORotate(new Vector3(0, 0, 180), _tweenDuration);
            isDisplayed = true;
            SetShopOpen(true);
            _planetRotator.enabled = false;
            ShopsToggle(2);
        }
    }
    public void ToggleUpgradeStorePanel()
    {
        if (_exchangePanel != null && _exchangePanel.activeSelf)
            return;

        if (isDisplayed)
        {
            _planetRotator.ZoomBack(zoomDuration);

            if (_backgroundImage != null)
            {
                StartCoroutine(SmoothScaleBackground(1f));
            }

            _shopPanel.DOAnchorPosY(_panelMiddlePosY, _tweenDuration);
            _toggleButton.DORotate(new Vector3(0, 0, 0), _tweenDuration);
            isDisplayed = false;
            SetShopOpen(false);
            SetStartPos();
            if (!_objectPlaceRotator.isRotating)
            {
                _planetRotator.enabled = true;
            }

        }
        else
        {
            _planetRotator.SaveAndZoomToMax(zoomDuration);

            if (_backgroundImage != null)
            {
                StartCoroutine(SmoothScaleBackground(0.93f));
            }

            _variantItemsParent.DOAnchorPos(new Vector3(0, -350, 0), 0.25f);
            _variantButton.Select();

            _shopPanel.DOAnchorPosY(_panelTopPosY, _tweenDuration);
            _toggleButton.DORotate(new Vector3(0, 0, 180), _tweenDuration);
            isDisplayed = true;
            SetShopOpen(true);
            ColorToggle(0);
            _planetRotator.enabled = false;
        }
    }

    public void ToggleLevelsPanel()
    {
        if (_exchangePanel != null && _exchangePanel.activeSelf)
            return;

        if (isLevelsDisplayed)
        {
            _bg.SetActive(false);

            if (_backgroundImage != null)
            {
                StartCoroutine(SmoothScaleBackground(1f));
            }

            _levelsPanel.DOAnchorPosX(_levelsPanelMiddlePosX, _tweenDuration);
            _menuArrow.DORotate(new Vector3(0, 0, 0), _tweenDuration);
            isLevelsDisplayed = false;

            if (!_objectPlaceRotator.isRotating)
            {
                _planetRotator.enabled = true;
            }
        }
        else
        {
            _bg.SetActive(true);

            if (_backgroundImage != null)
            {
                StartCoroutine(SmoothScaleBackground(0.93f));
            }

            _levelsPanel.DOAnchorPosX(_levelsPanelTopPosX, _tweenDuration);

            _menuArrow.DORotate(new Vector3(0, 0, 180), _tweenDuration);
            isLevelsDisplayed = true;
            _planetRotator.enabled = false;
        }
    }

    IEnumerator SmoothScaleBackground(float scale)
    {
        Vector3 initialScale = _backgroundImage.transform.localScale;
        Vector3 targetScale = new Vector3(scale, scale, scale);

        float elapsedTime = 0f;

        while (elapsedTime < 0.8f)
        {
            elapsedTime += Time.deltaTime;
            _backgroundImage.transform.localScale = Vector3.Lerp(initialScale, targetScale, elapsedTime / 0.8f);
            yield return null;
        }
        _backgroundImage.transform.localScale = targetScale;
    }

    public void ShopsToggle(int index)
    {
        Vector3 visiblePos = new Vector3(0, -350, 0);
        Vector3 hidePos = new Vector3(0, -1130, 0);

        _currentShopTabIndex = index;
        _variantItemsParent.DOAnchorPos(index == 0 ? visiblePos : hidePos, 0.25f);
        _upgradeItemsParent.DOAnchorPos(index == 1 ? visiblePos : hidePos, 0.25f);
        _shopItemsParent.DOAnchorPos(index == 2 ? visiblePos : hidePos, 0.25f);

        ColorToggle(index);
    }

    private void ColorToggle(int i)
    {
        ColorBlock variantColors = _variantButton.colors;
        ColorBlock upgradeColors = _upgradeButton.colors;
        ColorBlock shopColors = _shopButton.colors;

        variantColors.normalColor = (i == 0) ? new Color(0.12f, 0.45f, 1f, 0.5f) : Color.white;
        upgradeColors.normalColor = (i == 1) ? new Color(0.12f, 0.45f, 1f, 0.5f) : Color.white;
        shopColors.normalColor = (i == 2) ? new Color(0.12f, 0.45f, 1f, 0.5f) : Color.white;

        _variantButton.colors = variantColors;
        _upgradeButton.colors = upgradeColors;
        _shopButton.colors = shopColors;
    }
    private void SetStartPos()
    {
        _currentShopTabIndex = -1;
        _variantItemsParent.DOAnchorPos(new Vector3(0, -1130, 0), 0.25f);
        _upgradeItemsParent.DOAnchorPos(new Vector3(0, -1130, 0), 0.25f);
        _shopItemsParent.DOAnchorPos(new Vector3(0, -1130, 0), 0.25f);
    }


    public void OpenExchangePanel()
    {
        if (_exchangePanel == null || _exchangeMode == null ||
            _exchangePlanetDropdown == null || _exchangeDecreaseButton == null ||
            _exchangeIncreaseButton == null || _exchangeDiamondsAmountText == null ||
            _exchangeButton == null || _exchangePlanetBalanceText == null ||
            _exchangeDiamondPriceText == null || _exchangeTotalCostText == null ||
            _exchangeStatusText == null || _exchangeAvailableDiamondsText == null ||
            _exchangeMaxButton == null)
        {
            Debug.LogError("[ExchangeUI] Missing UI references.", this);
            return;
        }

        if (_exchangePanel.activeSelf || isDisplayed || isLevelsDisplayed)
            return;

        _exchangePlanetIds.Clear();
        _exchangePlanetIds.AddRange(_exchangeMode.OpenCurrencyExchange());

        var options = new List<TMP_Dropdown.OptionData>();

        foreach (int planetId in _exchangePlanetIds)
        {
            Sprite icon = _exchangeCurrencyController != null
                ? _exchangeCurrencyController.GetPlanetIcon(planetId)
                : null;

            options.Add(new TMP_Dropdown.OptionData(
                $"Planet {planetId}")
            {
                image = icon
            });
        }

        if (options.Count == 0)
            options.Add(new TMP_Dropdown.OptionData("No available planets"));

        _exchangePlanetDropdown.ClearOptions();
        _exchangePlanetDropdown.AddOptions(options);
        _exchangePlanetDropdown.SetValueWithoutNotify(0);
        _exchangePlanetDropdown.RefreshShownValue();
        _exchangePlanetDropdown.interactable = _exchangePlanetIds.Count > 0;

        _exchangeDiamondsAmount = 1;

        _exchangeRotationWasEnabled =
            _planetRotator != null && _planetRotator.enabled;

        if (_planetRotator != null)
            _planetRotator.enabled = false;

        _exchangePanel.SetActive(true);
        SetShopOpen(true);

        RefreshExchangePreview();
    }

    public void CloseExchangePanel()
    {
        if (_exchangePanel == null || !_exchangePanel.activeSelf)
            return;

        _exchangeMode?.CloseCurrencyExchange();
        _exchangePanel.SetActive(false);
        _exchangePlanetIds.Clear();

        SetShopOpen(false);

        if (_exchangeRotationWasEnabled &&
            _planetRotator != null &&
            !isDisplayed && !isLevelsDisplayed &&
            (_objectPlaceRotator == null || !_objectPlaceRotator.isRotating))
        {
            _planetRotator.enabled = true;
        }
    }

    public void SelectExchangePlanet(int index)
    {
        RefreshExchangePreview();
    }

    private void DecreaseExchangeAmount()
    {
        if (_exchangePanel == null || !_exchangePanel.activeSelf || _exchangeDiamondsAmount <= 1)
            return;

        _exchangeDiamondsAmount--;
        RefreshExchangePreview();
    }

    private void IncreaseExchangeAmount()
    {
        if (_exchangePanel == null || !_exchangePanel.activeSelf || _exchangeDiamondsAmount == int.MaxValue)
            return;

        _exchangeDiamondsAmount++;
        RefreshExchangePreview();
    }

    private void SetMaximumExchangeAmount()
    {
        if (_exchangePanel == null || !_exchangePanel.activeSelf)
            return;

        int index = _exchangePlanetDropdown.value;
        if (index < 0 || index >= _exchangePlanetIds.Count)
            return;

        int planetId = _exchangePlanetIds[index];
        if (_exchangeMode.TryGetCurrencyExchangeQuote(
            planetId, out var quote, out double planetMoney, out _))
        {
            _exchangeDiamondsAmount = _exchangeMode.GetMaxCurrencyExchangeDiamonds(
                quote, planetMoney, out _);
        }

        RefreshExchangePreview();
    }

    private void UpdateExchangeCurrencyIcons(int planetId)
    {
        Sprite icon = _exchangeCurrencyController != null
            ? _exchangeCurrencyController.GetCurrencyIcon(planetId)
            : null;

        if (_exchangeDiamondPriceCurrencyIcon != null)
        {
            _exchangeDiamondPriceCurrencyIcon.sprite = icon;
            _exchangeDiamondPriceCurrencyIcon.enabled = icon != null;
        }

        if (_exchangeTotalCostCurrencyIcon != null)
        {
            _exchangeTotalCostCurrencyIcon.sprite = icon;
            _exchangeTotalCostCurrencyIcon.enabled = icon != null;
        }

        if (_exchangePlanetBalanceCurrencyIcon != null)
        {
            _exchangePlanetBalanceCurrencyIcon.sprite = icon;
            _exchangePlanetBalanceCurrencyIcon.enabled = icon != null;
        }
        if (_exchangeBalanceCurrencyIcon != null)
        {
            _exchangeBalanceCurrencyIcon.sprite = icon;
            _exchangeBalanceCurrencyIcon.enabled = icon != null;
        }
    }

    private void SetExchangeStatus(string key, string fallback = "")
    {
        var localized = _exchangeStatusText.GetComponent<LeanLocalizedTextMeshProUGUI>();

        if (localized == null)
        {
            _exchangeStatusText.text = string.IsNullOrEmpty(key)
                ? fallback
                : LeanLocalization.GetTranslationText(key, key);
            return;
        }

        localized.FallbackText = fallback;
        localized.TranslationName = key;
        localized.UpdateLocalization();
    }
    private void RefreshExchangePreview()
    {
        _exchangeDiamondsAmountText.text = _exchangeDiamondsAmount.ToString();
        _exchangeDecreaseButton.interactable = _exchangeDiamondsAmount > 1;
        _exchangeIncreaseButton.interactable = _exchangeDiamondsAmount < int.MaxValue;

        UpdateExchangeCurrencyIcons(-1);
        _exchangeButton.interactable = false;
        _exchangeAvailableDiamondsText.text = "0";
        _exchangeMaxButton.interactable = false;
        _exchangePlanetBalanceText.text = "—";
        _exchangeDiamondPriceText.text = "—";
        _exchangeTotalCostText.text = _exchangeDiamondsAmount <= 0 ? "0" : "—";
        SetExchangeStatus("exchange_hint");

        if (_exchangePlanetIds.Count == 0)
        {
            _exchangeStatusText.text = "No available planets.";
            return;
        }

        int index = _exchangePlanetDropdown.value;

        if (index < 0 || index >= _exchangePlanetIds.Count)
            return;

        int planetId = _exchangePlanetIds[index];

        if (!_exchangeMode.TryGetCurrencyExchangeQuote(planetId, out MetaPlanetCurrencyExchange.ExchangeQuote quote, out double planetMoney, out string error))
        {
            SetExchangeStatus("", error);
            return;
        }

        UpdateExchangeCurrencyIcons(planetId);

        _exchangePlanetBalanceText.text = planetMoney.ToString("N0");
        _exchangeDiamondPriceText.text = quote.pricePerDiamond.ToString("N0");

        int maximum = _exchangeMode.GetMaxCurrencyExchangeDiamonds(
            quote, planetMoney, out string maximumError);
        _exchangeAvailableDiamondsText.text = maximum.ToString();
        _exchangeMaxButton.interactable = maximumError == null;

        int diamonds = _exchangeDiamondsAmount;

        if (diamonds <= 0)
        {
            if (maximumError != null)
                SetExchangeStatus("", maximumError);
            else
                SetExchangeStatus(maximum == 0
                    ? "exchange_not_enough_coins"
                    : "exchange_enter_amount_error");
            return;
        }

        double cost = Math.Ceiling(quote.pricePerDiamond * diamonds);

        if (double.IsNaN(cost) || double.IsInfinity(cost) || cost <= 0)
        {
            SetExchangeStatus("", maximumError ?? "Invalid exchange cost.");
            return;
        }

        _exchangeTotalCostText.text = cost.ToString("N0");

        if (maximumError != null)
        {
            SetExchangeStatus("", maximumError);
            return;
        }

        if (diamonds > maximum || planetMoney < cost)
        {
            SetExchangeStatus("exchange_not_enough_coins");
            return;
        }

        if (!_exchangeMode.CanRepresentCurrencyExchange(planetMoney, cost, diamonds))
        {
            SetExchangeStatus("", "Currency balances cannot represent this exchange.");
            return;
        }

        _exchangeButton.interactable = true;
    }

    public void ConfirmExchange()
    {
        if (_exchangePanel == null || !_exchangePanel.activeSelf || !_exchangeButton.interactable || _exchangePlanetIds.Count == 0)
            return;

        int diamonds = _exchangeDiamondsAmount;

        if (diamonds <= 0)
        {
            SetExchangeStatus("exchange_enter_amount_error");
            return;
        }

        int index = _exchangePlanetDropdown.value;

        if (index < 0 || index >= _exchangePlanetIds.Count)
            return;

        int planetId = _exchangePlanetIds[index];

        if (!_exchangeMode.TryGetCurrencyExchangeQuote(planetId, out MetaPlanetCurrencyExchange.ExchangeQuote quote, out _, out string error))
        {
            SetExchangeStatus("", error);
            return;
        }

        var result = _exchangeMode.TryExchangeCurrency(quote, diamonds, out _, out error);

        RefreshExchangePreview();

        if (result == MetaPlanetCurrencyExchange.ExchangeResult.Success)
        {
            SetExchangeStatus("exchange_success");
        }
        else if (result == MetaPlanetCurrencyExchange.ExchangeResult.WalletRejected &&
                 error == "Not enough planet currency.")
        {
            SetExchangeStatus("exchange_not_enough_coins");
        }
        else
        {
            SetExchangeStatus("", error ?? result.ToString());
        }
    }


    private static void SetShopOpen(bool isOpen)
    {
        MessageManager messageManager = MessageManager.Instance;

        if (messageManager != null)
            messageManager.SetShopOpen(isOpen);
    }
}
