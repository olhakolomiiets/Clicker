using System;
using System.Globalization;
using Lean.Localization;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed class AvatarItemUI : MonoBehaviour
{
    [SerializeField] private Image _avatar;
    [SerializeField] private TMP_Text _price;
    [SerializeField] private GameObject _priceGroup;
    [SerializeField] private Button _action;
    [SerializeField] private TMP_Text _actionLabel;
    [SerializeField] private GameObject _selectedIndicator;
    [SerializeField] private Sprite _purchaseSprite;
    [SerializeField] private Sprite _selectSprite;
    [SerializeField] private Sprite _selectedSprite;
    private UserManager _manager;
    private AvatarDefinition _definition;
    private Action<AvatarProfileResult, bool> _completed;
    private bool _busy;

    public void Bind(UserManager manager, AvatarDefinition definition, Action<AvatarProfileResult, bool> completed)
    {
        _manager = manager;
        _definition = definition;
        _completed = completed;
        _action.onClick.RemoveListener(Act);
        _action.onClick.AddListener(Act);
        Refresh();
    }

    public void Refresh()
    {
        if (_manager == null || _definition == null || _manager.ProfileContext == null) return;
        GameManager context = _manager.ProfileContext;
        bool owned = context.OwnsAvatar(_definition.Id);
        bool selected = context.SelectedAvatarId == _definition.Id;
        _avatar.sprite = context.Avatars.GetSprite(_definition.Id);
        _priceGroup.SetActive(!owned && !selected);
        _price.text = _definition.Price.ToString("G", CultureInfo.CurrentCulture);
        _actionLabel.gameObject.SetActive(owned || selected);
        _actionLabel.text = LeanLocalization.GetTranslationText(selected ? "Selected" : "Select", string.Empty);
        _action.image.sprite = selected ? _selectedSprite : owned ? _selectSprite : _purchaseSprite;
        _action.interactable = context.IsProfileReady && !_busy && !selected;
        _selectedIndicator.SetActive(selected);
    }

    private void Act()
    {
        if (_busy || _manager?.ProfileContext == null || _definition == null ||
            _manager.ProfileContext.SelectedAvatarId == _definition.Id) return;
        _busy = true;
        _action.interactable = false;
        try
        {
            bool purchase = !_manager.ProfileContext.OwnsAvatar(_definition.Id);
            AvatarProfileResult result = purchase
                ? _manager.PurchaseAvatar(_definition.Id) : _manager.SelectAvatar(_definition.Id);
            _completed?.Invoke(result, purchase);
        }
        finally { _busy = false; Refresh(); }
    }
}
