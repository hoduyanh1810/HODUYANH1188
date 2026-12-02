namespace MvcMovie.Services;

public sealed class MailSettings
{
    public string Mail { get; set; } = string.Empty;
    public string DisplayName { get; set; } = "MvcMovie";
    public string Password { get; set; } = string.Empty;
    public string Host { get; set; } = "smtp.gmail.com";
    public int Port { get; set; } = 465;
}
