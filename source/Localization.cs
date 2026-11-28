using System.Globalization;

namespace XboxAuthLauncher;

internal enum Message
{
    AlreadyOpen, PrepareFailed, GameDirMissing, ConfigNotFound, ConfigInvalidJson, ConfigReadFailed,
    ConfigAccessDenied, ConfigInvalid, UnsupportedMode, InvalidRelyingParty, ExeMissing,
    StateMismatch, SignInDeclined, TokenMissing, AmbiguousCallback, UserToken, GameToken, ProfileToken,
    ServiceHttpError, ServiceNeedsProfile, ServiceInvalidJson, IncompleteAuth, MissingProfile,
    GameAlreadyRunning, MicrosoftTitle, ClearingSession, SettingsFailed, SessionCleared,
    ContinueInWindow, UsePassword, PageLoadFailed, BrowserClosed, BrowserInitFailed,
    XboxTitle, LaunchFailed, RunningTitle, KeepOpen, FinishedTitle, Canceled, Timeout,
    NetworkFailed, ExchangeFailed, ErrorTitle, LogOpenFailed, SyntheticCookieFailed, SyntheticCookieMismatch,
    SignInTitle, Remember, SignIn, Forget, Log, Cancel, Back, Retry, Minimize, LaunchAgain,
    Language, RememberTip, PrivateTip, ForgetTip, LogTip, LanguageTip
}

internal sealed record UiText(Message Id, params object[] Args)
{
    public string Text => L.Text(Id, Args);
    public string English => L.English(Id, Args);
}

internal static class L
{
    public const string AppName = "XboxAuth Launcher";
    public static string Mode { get; private set; } = Resolve(null, CultureInfo.CurrentUICulture);
    public static bool Russian => Resolve(Mode, CultureInfo.CurrentUICulture) == "ru";
    public static string MicrosoftLocale => Russian ? "ru-RU" : "en-US";
    public static string Resolve(string? mode, CultureInfo systemCulture) => mode switch
    {
        "ru" => "ru",
        "en" => "en",
        _ => systemCulture.TwoLetterISOLanguageName.Equals("ru", StringComparison.OrdinalIgnoreCase) ? "ru" : "en"
    };
    public static void SetMode(string? mode) => Mode = Resolve(mode, CultureInfo.CurrentUICulture);
    public static string Text(Message id, params object[] args)
    {
        var pair = Messages[id];
        return string.Format(CultureInfo.CurrentCulture, Russian ? pair.Ru : pair.En, args);
    }
    public static string English(Message id, params object[] args) => string.Format(CultureInfo.InvariantCulture, Messages[id].En, args);

    private static readonly Dictionary<Message, (string En, string Ru)> Messages = new()
    {
        [Message.AlreadyOpen] = ("The launcher is already open. Check the taskbar; it may be minimized while a game is running.", "Лаунчер уже открыт. Проверь панель задач: во время игры он может быть свёрнут."),
        [Message.PrepareFailed] = ("Could not prepare the launch. Check the game folder and file access. Code: {0}.", "Не удалось подготовить запуск. Проверь папку игры и доступ к файлам. Код: {0}."),
        [Message.GameDirMissing] = ("Specify a game folder after --game-dir.", "После --game-dir укажи папку игры."),
        [Message.ConfigNotFound] = ("Place the launcher next to OnlineFix.json, or specify the game folder with --game-dir.", "Положи лаунчер рядом с OnlineFix.json или укажи папку через --game-dir."),
        [Message.ConfigInvalidJson] = ("Could not parse OnlineFix.json. Restore it from the matching Fix Repair package.", "Не удалось прочитать OnlineFix.json. Восстанови его из подходящего Fix Repair."),
        [Message.ConfigReadFailed] = ("Could not read the game files. Check the folder and OnlineFix.json.", "Не удалось прочитать файлы игры. Проверь папку и наличие OnlineFix.json."),
        [Message.ConfigAccessDenied] = ("Access to the game files was denied. Check folder permissions.", "Нет доступа к файлам игры. Проверь права на папку."),
        [Message.ConfigInvalid] = ("OnlineFix.json contains a missing setting or an invalid path. Restore the matching configuration.", "В OnlineFix.json отсутствует настройка или указан неверный путь. Восстанови подходящую конфигурацию."),
        [Message.UnsupportedMode] = ("This configuration is not supported: sendToken and photonIntegration must both be false.", "Эта конфигурация не поддерживается: sendToken и photonIntegration должны быть false."),
        [Message.InvalidRelyingParty] = ("OnlineFix.json must specify a valid relyingProvider (rp, http or https).", "В OnlineFix.json должен быть указан корректный relyingProvider (rp, http или https)."),
        [Message.ExeMissing] = ("The game executable was not found inside the selected folder.", "Исполняемый файл игры не найден внутри выбранной папки."),
        [Message.StateMismatch] = ("Microsoft returned a mismatched sign-in state. Start sign-in again.", "Microsoft вернул ответ с несовпадающим state. Начни вход заново."),
        [Message.SignInDeclined] = ("Microsoft did not complete sign-in. Try again with the intended account.", "Microsoft не завершил вход. Повтори вход с нужным аккаунтом."),
        [Message.TokenMissing] = ("Microsoft redirected without an Xbox access token.", "Microsoft завершил перенаправление без токена Xbox."),
        [Message.AmbiguousCallback] = ("Microsoft returned an ambiguous sign-in response. Try again.", "Microsoft вернул неоднозначный ответ входа. Повтори вход."),
        [Message.UserToken] = ("Requesting the Xbox user token…", "Получение пользовательского токена Xbox…"),
        [Message.GameToken] = ("Authorizing Xbox access for the game…", "Авторизация Xbox для игры…"),
        [Message.ProfileToken] = ("Loading the Xbox profile…", "Получение профиля Xbox…"),
        [Message.ServiceHttpError] = ("{0}: HTTP {1}{2}.", "{0}: HTTP {1}{2}."),
        [Message.ServiceNeedsProfile] = ("{0}: HTTP {1}{2}. Create an Xbox profile at xbox.com first.", "{0}: HTTP {1}{2}. Сначала создай профиль на xbox.com."),
        [Message.ServiceInvalidJson] = ("{0}: the server returned an unsupported response format.", "{0}: сервер вернул ответ в неизвестном формате."),
        [Message.IncompleteAuth] = ("Xbox returned an incomplete authentication response.", "Xbox вернул неполный ответ авторизации."),
        [Message.MissingProfile] = ("Xbox did not return a profile. Sign in again or check the account at xbox.com.", "Xbox не вернул профиль. Повтори вход или проверь аккаунт на xbox.com."),
        [Message.GameAlreadyRunning] = ("The game is already running. Close it before signing in again.", "Игра уже запущена. Закрой её перед новым входом."),
        [Message.MicrosoftTitle] = ("Microsoft sign-in", "Вход Microsoft"),
        [Message.ClearingSession] = ("Removing saved session", "Удаление сессии"),
        [Message.SettingsFailed] = ("Could not save settings. Sign-in is available, but your preferences may not be remembered.", "Не удалось сохранить настройки. Вход доступен, но выбор режима может не сохраниться."),
        [Message.SessionCleared] = ("Saved session removed. Microsoft will ask you to sign in again.", "Сессия удалена. При следующем входе Microsoft попросит войти заново."),
        [Message.ContinueInWindow] = ("Continue in this window using a password or code.", "Продолжи вход в этом окне — по паролю или коду."),
        [Message.UsePassword] = ("Use a password or code on the Microsoft page.", "Используй пароль или код на странице Microsoft."),
        [Message.PageLoadFailed] = ("The Microsoft page could not be loaded. Check your connection and try again. Code: {0}.", "Страница Microsoft не загрузилась. Проверь подключение и повтори вход. Код: {0}."),
        [Message.BrowserClosed] = ("The Microsoft window closed unexpectedly. Try signing in again.", "Окно Microsoft неожиданно закрылось. Повтори вход."),
        [Message.BrowserInitFailed] = ("Could not open Microsoft sign-in. Check Microsoft Edge WebView2 is installed. Code: {0}.", "Не удалось открыть вход Microsoft. Проверь наличие Microsoft Edge WebView2. Код: {0}."),
        [Message.XboxTitle] = ("Xbox sign-in", "Вход Xbox"),
        [Message.LaunchFailed] = ("Windows could not start the game. Check its files and try again.", "Windows не запустил игру. Проверь её файлы и попробуй ещё раз."),
        [Message.RunningTitle] = ("Game running", "Игра запущена"),
        [Message.KeepOpen] = ("Keep the launcher open until the game exits.", "Оставь лаунчер открытым до выхода из игры."),
        [Message.FinishedTitle] = ("Game closed", "Игра закрыта"),
        [Message.Canceled] = ("Sign-in canceled.", "Вход отменён."),
        [Message.Timeout] = ("The Xbox server did not respond in time. Try again.", "Сервер Xbox не ответил вовремя. Попробуй ещё раз."),
        [Message.NetworkFailed] = ("Could not reach the Xbox server. Check your connection and try again.", "Не удалось связаться с сервером Xbox. Проверь подключение и повтори вход."),
        [Message.ExchangeFailed] = ("Could not finish sign-in or start the game. Code: {0}.", "Не удалось завершить вход или запустить игру. Код: {0}."),
        [Message.ErrorTitle] = ("Sign-in error", "Ошибка входа"),
        [Message.LogOpenFailed] = ("Could not open the log.", "Не удалось открыть журнал."),
        [Message.SyntheticCookieFailed] = ("Synthetic cookie was not created.", "Тестовая cookie не создана."),
        [Message.SyntheticCookieMismatch] = ("Synthetic cookie persistence mismatch.", "Сохранение тестовой cookie не соответствует выбранному режиму."),
        [Message.SignInTitle] = ("Sign in with Microsoft", "Вход через Microsoft"),
        [Message.Remember] = ("Remember me", "Запомнить меня"),
        [Message.SignIn] = ("Sign in and launch", "Войти и запустить"),
        [Message.Forget] = ("Forget account", "Забыть аккаунт"),
        [Message.Log] = ("Log", "Журнал"),
        [Message.Cancel] = ("Cancel", "Отмена"),
        [Message.Back] = ("Back", "Назад"),
        [Message.Retry] = ("Retry", "Повторить"),
        [Message.Minimize] = ("Minimize", "Свернуть"),
        [Message.LaunchAgain] = ("Launch", "Запустить"),
        [Message.Language] = ("Language", "Язык"),
        [Message.RememberTip] = ("Save the Microsoft session on this computer. Microsoft may occasionally request verification again.", "Сохранить сессию Microsoft на этом компьютере. Иногда Microsoft запрашивает повторную проверку."),
        [Message.PrivateTip] = ("One-time sign-in without saving this session.", "Разовый вход без сохранения сессии этого запуска."),
        [Message.ForgetTip] = ("Remove the saved Microsoft session from the launcher.", "Удалить сохранённую сессию Microsoft из лаунчера."),
        [Message.LogTip] = ("Open the sign-in log. Passwords, codes and tokens are not logged.", "Открыть журнал входа. Пароли, коды и токены в него не записываются."),
        [Message.LanguageTip] = ("Interface language", "Язык интерфейса")
    };
}
