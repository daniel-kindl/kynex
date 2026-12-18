using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;

namespace Kynex.Infrastructure.Tests.Updates;

/// <summary>Answers each request with the next answer and records the request. A null answer throws a network failure.</summary>
internal sealed class FakeGitHub : HttpMessageHandler
{
    private readonly Queue<Func<HttpResponseMessage?>> _answers = new();

    public List<HttpRequestMessage> Requests { get; } = [];

    public void Answer(HttpStatusCode status, string body)
    {
        _answers.Enqueue(() => new HttpResponseMessage(status) { Content = new StringContent(body) });
    }

    public void Answer(byte[] body)
    {
        _answers.Enqueue(() => new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(body) });
    }

    public void AnswerBroken(byte[] start)
    {
        _answers.Enqueue(() => new HttpResponseMessage(HttpStatusCode.OK) { Content = new StreamContent(new BreakingStream(start)) });
    }

    public void Redirect(string location)
    {
        _answers.Enqueue(() =>
        {
            HttpResponseMessage response = new(HttpStatusCode.Found);
            response.Headers.Location = new Uri(location, UriKind.RelativeOrAbsolute);
            return response;
        });
    }

    public void FailNetwork()
    {
        _answers.Enqueue(() => null);
    }

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        Requests.Add(request);
        HttpResponseMessage? response = _answers.Dequeue()();
        return response is null ? throw new HttpRequestException("offline") : Task.FromResult(response);
    }
}
