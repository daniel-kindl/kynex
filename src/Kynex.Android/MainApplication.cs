using System;
using Android.App;
using Android.Runtime;
using Avalonia;
using Avalonia.Android;

namespace Kynex.Android;

/// <summary>The Android application that starts Avalonia.</summary>
/// <param name="handle">The Java object handle.</param>
/// <param name="ownership">How the runtime owns the handle.</param>
[Application]
public sealed class MainApplication(IntPtr handle, JniHandleOwnership ownership)
    : AvaloniaAndroidApplication<KynexApp>(handle, ownership)
{
    /// <summary>Uses Inter, the typeface of the headless UI tests, so a device renders the verified text layout.</summary>
    /// <param name="builder">The application builder.</param>
    /// <returns>The builder with the Inter font.</returns>
    protected override AppBuilder CustomizeAppBuilder(AppBuilder builder)
    {
        return base.CustomizeAppBuilder(builder).WithInterFont();
    }
}
