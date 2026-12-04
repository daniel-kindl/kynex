using System;
using Android.App;
using Android.Runtime;
using Avalonia.Android;

namespace Kynex.Android;

/// <summary>The Android application that starts Avalonia.</summary>
[Application]
public sealed class MainApplication(IntPtr handle, JniHandleOwnership ownership)
    : AvaloniaAndroidApplication<KynexApp>(handle, ownership);
