using System.Net;

namespace TagBites.IO.Http;

internal class TimeoutWebClient : WebClient
{
    /// <summary>
    /// Time in milliseconds
    /// </summary>
    public int Timeout { get; set; }
    public IDictionary<string, string> RequestHeaders { get; set; } = new Dictionary<string, string>();

    public TimeoutWebClient()
    {
        Timeout = 10000;
    }
    public TimeoutWebClient(int timeout)
    {
        Timeout = timeout;
    }


    protected override WebRequest GetWebRequest(Uri address)
    {
        foreach (var header in RequestHeaders)
            Headers.Set(header.Key, header.Value);

        var result = base.GetWebRequest(address);
        result.Timeout = Timeout;
        return result;
    }
}
