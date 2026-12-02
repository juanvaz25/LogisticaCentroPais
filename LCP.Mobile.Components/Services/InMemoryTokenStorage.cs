using LCP.Shared.DTOs;

namespace LCP.Mobile.Components.Services;

public class InMemoryTokenStorage : ITokenStorage
{
    private string? _token;
    private UsuarioDto? _user;
    private DateTime? _expiration;
    private DateTime? _lastActivity;
    private bool _sessionExpiredFlag = false;
    private bool _introShown = false;
    private string _apiBaseUrl;

    public InMemoryTokenStorage(string defaultBaseUrl = "https://logisticacentropais.runasp.net")
    {
        _apiBaseUrl = defaultBaseUrl;
    }

    public event Action? OnChange;

    public bool CheckAndClearSessionExpired()
    {
        if (_sessionExpiredFlag)
        {
            _sessionExpiredFlag = false;
            return true;
        }
        return false;
    }

    public async Task<bool> IsTokenExpiredAsync()
    {
        if (string.IsNullOrWhiteSpace(_token))
        {
            // Sin token no hay sesión activa que expire
            return false;
        }

        var now = DateTime.UtcNow;

        // Regla: 30 minutos de vigencia total o 30 minutos de inactividad
        if (_expiration.HasValue && now > _expiration.Value)
        {
            await ExpireSessionAsync();
            return true;
        }

        if (_lastActivity.HasValue && (now - _lastActivity.Value) > TimeSpan.FromMinutes(30))
        {
            await ExpireSessionAsync();
            return true;
        }

        return false;
    }

    private Task ExpireSessionAsync()
    {
        _sessionExpiredFlag = true;
        _token = null;
        _user = null;
        _expiration = null;
        _lastActivity = null;
        OnChange?.Invoke();
        return Task.CompletedTask;
    }

    public async Task<bool> IsAuthenticatedAsync()
    {
        if (string.IsNullOrWhiteSpace(_token) || _user == null)
        {
            return false;
        }

        if (await IsTokenExpiredAsync())
        {
            return false;
        }

        return true;
    }

    public async Task<string?> GetTokenAsync()
    {
        if (string.IsNullOrWhiteSpace(_token) || await IsTokenExpiredAsync())
        {
            return null;
        }
        await TouchActivityAsync();
        return _token;
    }

    public Task SetTokenAsync(string token, DateTime? expiration = null)
    {
        _token = token;
        _lastActivity = DateTime.UtcNow;
        _expiration = expiration ?? DateTime.UtcNow.AddMinutes(30);
        _sessionExpiredFlag = false;
        OnChange?.Invoke();
        return Task.CompletedTask;
    }

    public Task ClearTokenAsync()
    {
        _token = null;
        _user = null;
        _expiration = null;
        _lastActivity = null;
        _sessionExpiredFlag = false; // El cierre de sesión voluntario NO es expiración
        OnChange?.Invoke();
        return Task.CompletedTask;
    }

    public async Task<UsuarioDto?> GetUserAsync()
    {
        if (string.IsNullOrWhiteSpace(_token) || await IsTokenExpiredAsync())
        {
            return null;
        }
        await TouchActivityAsync();
        return _user;
    }

    public Task SetUserAsync(UsuarioDto user)
    {
        _user = user;
        _lastActivity = DateTime.UtcNow;
        OnChange?.Invoke();
        return Task.CompletedTask;
    }

    public Task TouchActivityAsync()
    {
        if (!string.IsNullOrWhiteSpace(_token))
        {
            _lastActivity = DateTime.UtcNow;
        }
        return Task.CompletedTask;
    }

    public Task<bool> IsIntroShownAsync()
    {
        return Task.FromResult(_introShown);
    }

    public Task SetIntroShownAsync(bool shown)
    {
        _introShown = shown;
        return Task.CompletedTask;
    }

    public Task<string> GetApiBaseUrlAsync()
    {
        return Task.FromResult(_apiBaseUrl);
    }

    public Task SetApiBaseUrlAsync(string url)
    {
        if (!string.IsNullOrWhiteSpace(url))
        {
            _apiBaseUrl = url.TrimEnd('/');
            OnChange?.Invoke();
        }
        return Task.CompletedTask;
    }
}
