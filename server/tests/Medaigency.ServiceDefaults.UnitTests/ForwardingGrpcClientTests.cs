using Medaigency.ServiceDefaults;

namespace Medaigency.ServiceDefaults.UnitTests;

public sealed class ForwardingGrpcClientTests
{
    [Theory]
    [InlineData("http://localhost:5116", false, true)]
    [InlineData("http://127.0.0.1:5116", false, true)]
    [InlineData("http://routing:5116", false, false)]
    [InlineData("http://routing:5116", true, true)]
    [InlineData("http://routing.example.org:5116", true, false)]
    [InlineData("http://10.0.0.5:5116", true, false)]
    [InlineData("http://[2001:db8::1]:5116", true, false)]
    [InlineData("https://routing:5116", true, false)]
    public void Tokens_go_over_plain_http_only_to_this_machine_or_an_allowed_service_name(string address, bool allowPrivateNames, bool expected) =>
        Assert.Equal(expected, ForwardingGrpcClient.AllowsTokenOverHttp(new Uri(address), allowPrivateNames));
}
