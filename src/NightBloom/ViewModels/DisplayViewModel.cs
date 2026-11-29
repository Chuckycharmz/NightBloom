using System.ComponentModel;
using System.Runtime.CompilerServices;
using NightBloom.Localization;
using NightBloom.Models;

namespace NightBloom.ViewModels;

/// <summary>Enveloppe observable d'un <see cref="DisplayInfo"/>: la carte se met à jour sans être recréée.</summary>
public sealed class DisplayViewModel(DisplayInfo model) : INotifyPropertyChanged
{
    private static readonly string[] ProjectedProperties =
    [
        nameof(FriendlyName), nameof(StateText), nameof(Id), nameof(GdiDeviceName), nameof(HdrCapability),
        nameof(Tone), nameof(ErrorMessage), nameof(IsHdrEnabled), nameof(CanControlHdr),
        nameof(IsPrimary), nameof(HasError), nameof(SwitchToolTip), nameof(DetailsText), nameof(DetailsToolTip),
        nameof(CapabilityText), nameof(IsHdrCapable), nameof(ResolutionText), nameof(RefreshRateText),
        nameof(BitsText), nameof(ConnectionText), nameof(SpecsText), nameof(PreviewWidth), nameof(PreviewHeight)
    ];

    private const double PreviewMaxWidth = 168;
    private const double PreviewMaxHeight = 112;

    private DisplayInfo _model = model;
    private bool _isBusy;
    private bool _isDefault;
    private int _number;

    public DisplayInfo Model => _model;
    public string Id => _model.Id;
    public string FriendlyName => _model.FriendlyName;
    public string StateText => _model.StateText;
    public string GdiDeviceName => _model.GdiDeviceName;
    public bool IsPrimary => _model.IsPrimary;
    public HdrCapability HdrCapability => _model.HdrCapability;
    public StatusTone Tone => _model.Tone;
    public string? ErrorMessage => _model.ErrorMessage;
    public bool HasError => !string.IsNullOrWhiteSpace(_model.ErrorMessage);
    public string? SwitchToolTip => _model.CanControlHdr ? null : _model.BlockedReason;
    public bool IsHdrEnabled => _model.HdrState == HdrState.Enabled;
    public bool CanControlHdr => _model.CanControlHdr && !_isBusy;
    public string CapabilityText => _model.CapabilityText;
    public bool IsHdrCapable => _model.HdrCapability == HdrCapability.Supported;
    public string ResolutionText => _model.ResolutionText;
    public string RefreshRateText => _model.RefreshRateText;
    public string BitsText => _model.BitsPerColorChannel > 0 ? $"{_model.BitsPerColorChannel} bits" : string.Empty;
    public string ConnectionText => _model.ConnectionText;

    /// <summary>Ligne de caractéristiques : « 2560 × 1440 · 360 Hz · 10 bits · DisplayPort ».</summary>
    public string SpecsText => string.Join(" · ", new[] { ResolutionText, RefreshRateText, BitsText, ConnectionText }.Where(part => part.Length > 0));

    /// <summary>Taille de l'écran dans le mur d'écrans, à son vrai ratio (portrait compris).</summary>
    public double PreviewWidth => Preview.Width;
    public double PreviewHeight => Preview.Height;
    private (double Width, double Height) Preview =>
        ScreenShape.Fit(ScreenShape.AspectRatio(_model.PixelWidth, _model.PixelHeight), PreviewMaxWidth, PreviewMaxHeight);

    /// <summary>Cible du raccourci global et des nouveaux profils.</summary>
    public bool IsDefault
    {
        get => _isDefault;
        set { if (_isDefault == value) return; _isDefault = value; OnPropertyChanged(); }
    }

    /// <summary>Numéro affiché par « Identifier les écrans ».</summary>
    public int Number
    {
        get => _number;
        set { if (_number == value) return; _number = value; OnPropertyChanged(); }
    }

    public string DetailsText
    {
        get
        {
            var parts = new List<string> { _model.CapabilityText };
            if (_model.ResolutionText.Length > 0) parts.Add(_model.ResolutionText);
            if (_model.RefreshRateText.Length > 0) parts.Add(_model.RefreshRateText);
            if (_model.BitsPerColorChannel > 0) parts.Add($"{_model.BitsPerColorChannel} bits");
            return string.Join("  ·  ", parts);
        }
    }

    public string DetailsToolTip
    {
        get
        {
            var parts = new List<string>();
            if (_model.ConnectionText.Length > 0) parts.Add(Loc.F("Display.Connection", _model.ConnectionText));
            if (_model.GdiDeviceName.Length > 0) parts.Add(Loc.F("Display.Output", _model.GdiDeviceName));
            return parts.Count == 0 ? _model.FriendlyName : string.Join(Environment.NewLine, parts);
        }
    }

    public bool IsBusy
    {
        get => _isBusy;
        set
        {
            if (_isBusy == value) return;
            _isBusy = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(CanControlHdr));
        }
    }

    public void Update(DisplayInfo model)
    {
        _model = model;
        foreach (var property in ProjectedProperties) OnPropertyChanged(property);
    }

    /// <summary>Repris tel quel par les lecteurs d'écran pour annoncer la carte.</summary>
    public override string ToString() => $"{_model.FriendlyName} — {_model.StateText}";

    public event PropertyChangedEventHandler? PropertyChanged;
    private void OnPropertyChanged([CallerMemberName] string? name = null) => PropertyChanged?.Invoke(this, new(name));
}
