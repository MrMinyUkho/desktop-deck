using System.Net.Sockets;

namespace DesktopDeck;

public static class ConnectionErrors {
    public static string Explain(DeckSettings settings, Exception error) {
        string detail = error.Message;
        if (settings.ConnectionKind == "wifi") {
            if (error is SocketException socket) {
                return socket.SocketErrorCode switch {
                    SocketError.ConnectionRefused => "Wi-Fi: планшет доступен, но Desktop Deck не принимает подключение. Открой приложение и проверь порт.",
                    SocketError.HostNotFound => "Wi-Fi: адрес планшета не найден. Проверь IP в настройках.",
                    SocketError.NetworkUnreachable or SocketError.HostUnreachable => "Wi-Fi: сеть или планшет недоступны. Проверь, что оба устройства в одной сети.",
                    _ => "Wi-Fi: соединение прервано. Проверь сеть и приложение на планшете."
                };
            }
            return "Wi-Fi: нет ответа от приложения на планшете. Проверь IP, порт и сеть. · " + detail;
        }
        if (settings.ConnectionKind == "serial") {
            return "COM: контроллер недоступен. Проверь порт и USB-кабель. · " + detail;
        }
        if (detail.Contains("unauthorized", StringComparison.OrdinalIgnoreCase)) {
            return "USB: разреши отладку для этого компьютера на планшете.";
        }
        if (detail.Contains("device", StringComparison.OrdinalIgnoreCase) || error is System.ComponentModel.Win32Exception) {
            return "USB: планшет не обнаружен. Проверь кабель, отладку USB и путь к adb.exe. · " + detail;
        }
        return "USB: связь с приложением потеряна; переподключение автоматически. · " + detail;
    }
}
