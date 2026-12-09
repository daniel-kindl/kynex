using System;
using Avalonia;
using Avalonia.Animation;
using Avalonia.Animation.Easings;
using Avalonia.Controls;
using Avalonia.Controls.Platform;

namespace Kynex.App.Views;

/// <summary>
/// Makes its child shorter by the part of it that the keyboard covers, so the bottom action stays above the keyboard
/// (AC-056). Android draws the app edge to edge, so soft input AdjustResize does not resize the view.
/// </summary>
/// <remarks>
/// <para>
/// It does the work of <see cref="InputPaneAwareDecorator"/> with the Resize behavior, and it also reads the keyboard
/// again at each change of the safe area. Avalonia 12.2.1 on Android 11 and later tells of a keyboard change only when
/// the keyboard animation starts. When Android closes the keyboard with the predictive back animation, for example
/// with the back button while the keyboard shows, the keyboard is still open at that start. When the animation ends,
/// Avalonia raises no state change, but it applies the new insets and raises <see cref="IInsetsManager.SafeAreaChanged"/>.
/// </para>
/// </remarks>
[System.Diagnostics.CodeAnalysis.SuppressMessage(
    "Maintainability",
    "CA1501:Avoid excessive inheritance",
    Justification = "Decorator brings its levels from Avalonia. The space adds no level of its own.")]
public sealed partial class KeyboardSpace : Decorator
{
    private IInputPane? _inputPane;
    private IInsetsManager? _insets;

    /// <summary>The height that the keyboard covers at the end of its animation.</summary>
    private double _target;

    static KeyboardSpace()
    {
        AffectsMeasure<KeyboardSpace>(CoveredProperty);
    }

    /// <summary>Gets or sets the height that the keyboard covers. A transition moves it with the keyboard animation.</summary>
    [GeneratedStyledProperty]
    internal partial double Covered { get; set; }

    /// <summary>Reads the keyboard and sets the space that it covers.</summary>
    /// <param name="state">The state of the keyboard.</param>
    /// <param name="occluded">The part of the top level that the keyboard covers.</param>
    /// <param name="duration">The time of the keyboard animation, or zero for no animation.</param>
    /// <param name="easing">The easing of the keyboard animation, or null for a linear one.</param>
    internal void Refresh(InputPaneState state, Rect occluded, TimeSpan duration, IEasing? easing)
    {
        double covered = 0d;
        if (state == InputPaneState.Open && VisualRoot is Visual root)
        {
            Rect own = new Rect(Bounds.Size).TransformToAABB(this.TransformToVisual(root) ?? Matrix.Identity);
            covered = occluded.Intersect(own).Height;
        }

        Transitions = duration > TimeSpan.Zero
            ? [new DoubleTransition { Property = CoveredProperty, Duration = duration, Easing = easing as Easing ?? new LinearEasing() }]
            : null;
        _target = covered;
        Covered = covered;
    }

    /// <inheritdoc/>
    protected override Size MeasureOverride(Size availableSize)
    {
        SetCurrentValue(PaddingProperty, new Thickness(0, 0, 0, Covered));
        return base.MeasureOverride(availableSize);
    }

    /// <inheritdoc/>
    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        TopLevel? top = TopLevel.GetTopLevel(this);
        _inputPane = top?.InputPane;
        _insets = top?.InsetsManager;
        _inputPane?.StateChanged += OnStateChanged;
        _insets?.SafeAreaChanged += OnSafeAreaChanged;
    }

    /// <inheritdoc/>
    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        _inputPane?.StateChanged -= OnStateChanged;
        _insets?.SafeAreaChanged -= OnSafeAreaChanged;
        _inputPane = null;
        _insets = null;
        Transitions = null;
        _target = 0d;
        Covered = 0d;
    }

    private void OnStateChanged(object? sender, InputPaneStateEventArgs e)
    {
        if (_inputPane is { } pane)
        {
            Refresh(pane.State, pane.OccludedRect, e.AnimationDuration, e.Easing);
        }
    }

    private void OnSafeAreaChanged(object? sender, SafeAreaChangedArgs e)
    {
        // Only a closed keyboard that still has space at the end of its animation needs a new read. A closing animation
        // already ends at no space, so the read does not cut it short.
        if (_inputPane is { State: InputPaneState.Closed } pane && _target > 0d)
        {
            Refresh(pane.State, pane.OccludedRect, TimeSpan.Zero, easing: null);
        }
    }
}
