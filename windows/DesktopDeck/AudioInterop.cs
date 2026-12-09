namespace DesktopDeck;

/// <summary>
/// Activate as object, then QueryInterface for the caller's interface. MMDeviceEnumerator
/// can return the same COM identity to different clients; typed coclass casts are unsafe.
/// </summary>
public static class AudioInterop {
    public static object CreateDeviceEnumerator() => Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("BCDE0395-E52F-467C-8E3D-C4579291692E"), throwOnError: true)!)!;
}
