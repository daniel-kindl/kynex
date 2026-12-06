using System.Text.Json;
using Kynex.Core.Updates;
using Kynex.Tests.Updates;
using Xunit;

namespace Kynex.Core.Tests.Updates;

public sealed class CanonicalJsonTests
{
    [Theory]
    [InlineData("{}")]
    [InlineData(/*lang=json*/ "{'a':1,'b':'x'}")]
    [InlineData(/*lang=json*/ "{'a':[1,2],'b':{'c':true,'d':false}}")]
    [InlineData(/*lang=json*/ "{'B':0,'a':-5}")]
    [InlineData(/*lang=json*/ "{'k':'https://github.com/a-b/c_d/v1.2.3+='}")]
    public void AcceptsCanonicalJson(string json)
    {
        using JsonDocument? document = CanonicalJson.Parse(TestJson.Bytes(json), 1024);

        Assert.NotNull(document);
        Assert.Equal(JsonValueKind.Object, document.RootElement.ValueKind);
    }

    [Theory]
    [InlineData("{ }")]
    [InlineData(/*lang=json*/ "{'a': 1}")]
    [InlineData(/*lang=json*/ "{'a':1}\n")]
    [InlineData(/*lang=json*/ "\n{'a':1}")]
    [InlineData(/*lang=json*/ "{'b':1,'a':2}")]
    [InlineData(/*lang=json*/ "{'a':1,'a':1}")]
    [InlineData(/*lang=json*/ "{'a':1.0}")]
    [InlineData(/*lang=json*/ "{'a':1e2}")]
    [InlineData(/*lang=json*/ "{'a':-0}")]
    [InlineData(/*lang=json*/ "{'a':null}")]
    [InlineData(/*lang=json*/ "{'a':'\\u0041'}")]
    [InlineData(/*lang=json*/ "{'a':'x\\'y'}")]
    [InlineData(/*lang=json*/ "{'a':'x\\\\y'}")]
    [InlineData(/*lang=json*/ "{'a':'\\/'}")]
    [InlineData(/*lang=json*/ "{'a':'\t'}")]
    [InlineData(/*lang=json*/ "{'a':1,}")]
    [InlineData("{'a':1}{}")]
    [InlineData(/*lang=json*/ "{'a':1} ")]
    [InlineData("[1]")]
    [InlineData("'a'")]
    [InlineData(/*lang=json*/ "{'a':99999999999999999999}")]
    [InlineData(/*lang=json*/ "{/*c*/'a':1}")]
    [InlineData("")]
    public void RejectsJsonThatIsNotCanonical(string json)
    {
        Assert.Null(CanonicalJson.Parse(TestJson.Bytes(json), 1024));
    }

    [Fact]
    public void RejectsNonAsciiText()
    {
        byte[] json = TestJson.Bytes(/*lang=json*/ "{'a':'\u00e9'}");

        Assert.Null(CanonicalJson.Parse(json, 1024));
    }

    [Fact]
    public void RejectsAByteOrderMark()
    {
        byte[] json = [0xEF, 0xBB, 0xBF, .. TestJson.Bytes(/*lang=json*/ "{'a':1}")];

        Assert.Null(CanonicalJson.Parse(json, 1024));
    }

    [Fact]
    public void RejectsInputOverTheLimit()
    {
        byte[] json = TestJson.Bytes("{'a':'" + new string('x', 100) + "'}");

        Assert.Null(CanonicalJson.Parse(json, json.Length - 1));
        using JsonDocument? document = CanonicalJson.Parse(json, json.Length);
        Assert.NotNull(document);
    }

    [Fact]
    public void RejectsDeepNesting()
    {
        string json = new string('[', 40) + new string(']', 40);

        Assert.Null(CanonicalJson.Parse(TestJson.Bytes("{'a':" + json + "}"), 1024));
    }
}
