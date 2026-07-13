using Microsoft.Extensions.Options;

namespace MultiImpl;

public sealed class EmailOptionsReader(IOptions<EmailOptions> options)
{
    public string FromAddress => options.Value.FromAddress;
}
