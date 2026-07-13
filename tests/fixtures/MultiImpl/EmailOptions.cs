namespace MultiImpl;

// Only ever bound via IOptions<EmailOptions> below - never "called", would look dead without keptBy:config.
public sealed class EmailOptions
{
    public string FromAddress { get; set; } = string.Empty;
}
