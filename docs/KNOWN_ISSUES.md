# Known issues and fixes

## Empty volume mixer — fixed in Windows 0.4.1

The first public preview could show only master volume although Windows had active audio sessions. The cause was a COM runtime-callable-wrapper identity conflict: endpoint monitoring and session enumeration declared the same MMDeviceEnumerator coclass as different managed classes. When both were alive, a typed coclass activation threw InvalidCastException (0x80004002). The runtime caught the error and sent an empty session list, misleading the tablet into showing the no-applications message.

0.4.1 activates the COM object through a shared factory and queries the required interface without casting it to either duplicate coclass. Both declarations were removed. A regression check holds the master endpoint and multiple session clients simultaneously, including session suspension/rebinding. Transition-only diagnostics now retain the session error/category instead of hiding it entirely.

The fix was confirmed on the physical tablet: Discord, NVIDIA, World of Tanks and system sounds appeared together with their icons. Playback volume and mute were not changed for this verification. Actual touch control remains user-tested; this confirmation does not claim exhaustive mixer coverage.

Update the Windows component to 0.4.1. Android 0.4.0 is compatible and does not need an update for this fix. Physical UART hardware remains unverified.
