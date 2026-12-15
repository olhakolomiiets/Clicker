using System.Collections.Generic;
using GoldCards.UI;
using Lean.Localization;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed class UserProfilePanel : WindowView
{
    [SerializeField] private Image _currentAvatar;
    [SerializeField] private TMP_Text _name;
    [SerializeField] private TMP_InputField _nameInput;
    [SerializeField] private Button _changeName;
    [SerializeField] private Button _saveName;
    [SerializeField] private Transform _content;
    [SerializeField] private AvatarItemUI _itemPrefab;
    [SerializeField] private TMP_Text _status;
    private readonly List<AvatarItemUI> _items = new();
    private UserManager _manager;
    private double _lastDiamonds = double.NaN;
    private bool _lastReady;
    private string _messageKey;
    private string _lastSyncStatusKey;
    private AvatarCatalog _boundCatalog;

    protected override void Awake()
    {
        base.Awake();
        _changeName.onClick.AddListener(BeginNameEdit);
        _saveName.onClick.AddListener(SaveName);
    }

    public void Open(UserManager manager)
    {
        if (_manager != null) _manager.OnProfileChanged -= Refresh;
        if (_manager != manager) ClearItems();
        _manager = manager;
        _messageKey = null;
        _nameInput.text = manager.CurrentName ?? string.Empty;
        SetNameEditing(false);
        // Reopening replaces the removed Retry Sync button after automatic attempts are exhausted.
        if (manager.SyncStatusKey == "profile_sync_error") manager.RetryAvatarSync();
        if (gameObject.activeSelf) Bind();
        Show();
    }

    private void OnEnable()
    {
        LeanLocalization.OnLocalizationChanged += Refresh;
        Bind();
    }

    private void Bind()
    {
        if (_manager == null) return;
        _manager.OnProfileChanged -= Refresh;
        _manager.OnProfileChanged += Refresh;
        Refresh();
    }

    private void ClearItems()
    {
        foreach (var item in _items) Destroy(item.gameObject);
        _items.Clear();
        _boundCatalog = null;
    }

    private void BindItems(AvatarCatalog catalog)
    {
        if (_boundCatalog == catalog) return;
        ClearItems();
        _boundCatalog = catalog;
        if (catalog != null && catalog.Avatars != null)
            foreach (var avatar in catalog.Avatars)
            {
                if (avatar == null) continue;
                AvatarItemUI item = Instantiate(_itemPrefab, _content);
                item.Bind(_manager, avatar, ShowAvatarResult);
                _items.Add(item);
            }
    }

    private void OnDisable()
    {
        LeanLocalization.OnLocalizationChanged -= Refresh;
        if (_manager != null) _manager.OnProfileChanged -= Refresh;
        SetNameEditing(false);
    }

    protected override void OnDestroy()
    {
        _changeName.onClick.RemoveListener(BeginNameEdit);
        _saveName.onClick.RemoveListener(SaveName);
        base.OnDestroy();
    }

    private void Update()
    {
        if (_manager?.ProfileContext == null) return;
        if (_lastDiamonds != _manager.ProfileContext.Diamonds || _lastReady != _manager.ProfileContext.IsProfileReady ||
            _lastSyncStatusKey != _manager.SyncStatusKey)
            Refresh();
    }

    private void Refresh()
    {
        if (_manager?.ProfileContext == null) return;
        GameManager context = _manager.ProfileContext;
        _lastDiamonds = context.Diamonds;
        _lastReady = context.IsProfileReady;
        _lastSyncStatusKey = _manager.SyncStatusKey;
        BindItems(context.Avatars);
        _name.text = string.IsNullOrWhiteSpace(context.UserName)
            ? LeanLocalization.GetTranslationText("profile_player", string.Empty) : context.UserName;
        if (context.Avatars != null) _currentAvatar.sprite = context.Avatars.GetSprite(context.SelectedAvatarId);
        _changeName.interactable = context.IsProfileReady;
        _saveName.interactable = context.IsProfileReady;
        string syncStatus = LeanLocalization.GetTranslationText(_lastSyncStatusKey, string.Empty);
        _status.text = string.IsNullOrEmpty(_messageKey) ? syncStatus :
            LeanLocalization.GetTranslationText(_messageKey, string.Empty) +
            (_lastSyncStatusKey == "profile_sync_error" ? "\n" + syncStatus : string.Empty);
        foreach (var item in _items) item.Refresh();
    }

    private void BeginNameEdit()
    {
        if (_manager == null) return;
        _nameInput.text = _manager.CurrentName ?? string.Empty;
        SetNameEditing(true);
        _nameInput.ActivateInputField();
    }

    private void SetNameEditing(bool editing)
    {
        _name.gameObject.SetActive(!editing);
        _changeName.gameObject.SetActive(!editing);
        _nameInput.gameObject.SetActive(editing);
        _saveName.gameObject.SetActive(editing);
    }

    public override void Hide()
    {
        SetNameEditing(false);
        base.Hide();
    }

    private void SaveName()
    {
        AvatarProfileResult result = _manager.UpdateNickname(_nameInput.text);
        if (result == AvatarProfileResult.Success || result == AvatarProfileResult.Unchanged) SetNameEditing(false);
        ShowResult(result);
    }

    private void ShowAvatarResult(AvatarProfileResult result, bool purchase)
    {
        ShowResult(result);
        if (result == AvatarProfileResult.Success && purchase)
        {
            _messageKey = "profile_avatar_purchased";
            Refresh();
        }
    }

    private void ShowResult(AvatarProfileResult result)
    {
        _messageKey = result switch
        {
            AvatarProfileResult.Success or AvatarProfileResult.Unchanged => null,
            AvatarProfileResult.InsufficientDiamonds => "profile_not_enough_diamonds",
            AvatarProfileResult.SaveFailed => "profile_save_failed",
            AvatarProfileResult.InvalidData => "profile_invalid_data",
            AvatarProfileResult.NotReady => "profile_not_ready",
            _ => "profile_action_failed"
        };
        Refresh();
    }
}
