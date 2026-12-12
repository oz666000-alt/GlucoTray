using System;
using System.Net;

namespace GlucoTray
{
    internal static class NetworkRequest
    {
        // Retry only failed name resolution: no HTTP request reached the server.
        // Never change region or bypass TLS validation to work around a network failure.
        internal static T Execute<T>(Func<T> send, Action retryDelay)
        {
            for (int attempt = 0; ; attempt++)
            {
                try { return send(); }
                catch (WebException error)
                {
                    bool dns = error.Status == WebExceptionStatus.NameResolutionFailure || error.Status == WebExceptionStatus.ProxyNameResolutionFailure;
                    if (dns && attempt == 0) { retryDelay(); continue; }
                    HttpWebResponse response = error.Response as HttpWebResponse;
                    if (response != null)
                    {
                        int code = (int)response.StatusCode;
                        response.Close();
                        throw new Exception("Сервер LibreLinkUp ответил кодом " + code + ". Попробуйте позже. Если ошибка повторяется, сообщите этот код Ольге.");
                    }
                    if (dns) throw new Exception("Компьютер не смог найти сервер LibreLinkUp. Повторная попытка тоже не удалась.\n\nЭто ошибка соединения, а не сообщение о неверном пароле. Проверьте интернет. Можно попробовать подключить компьютер к точке доступа телефона и повторить вход.\n\nКод для поддержки: " + error.Status);
                    if (error.Status == WebExceptionStatus.TrustFailure || error.Status == WebExceptionStatus.SecureChannelFailure)
                        throw new Exception("Не удалось установить защищённое соединение с LibreLinkUp. Проверьте дату и время Windows и сообщите об ошибке Ольге. Не отключайте защиту компьютера.\n\nКод для поддержки: " + error.Status);
                    throw new Exception("Не удалось получить ответ LibreLinkUp. Проверьте интернет и повторите попытку. Переустанавливать программу и менять пароль из-за этой ошибки не нужно.\n\nКод для поддержки: " + error.Status);
                }
            }
        }
    }
}
