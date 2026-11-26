using System.Text.Json;
using Hostpanel.Sdk.Plugins.Registrar;
using Innovayse.Hostpanel.Plugins.RegRu.Domain;
using Innovayse.Hostpanel.Plugins.RegRu.Domain.Enums;
using Innovayse.Hostpanel.Plugins.RegRu.Infrastructure.Json;
using Innovayse.Hostpanel.Plugins.RegRu.Tests.Fixtures;

namespace Innovayse.Hostpanel.Plugins.RegRu.Tests.Infrastructure;

/// <summary>
/// The small readers of the answers of REG.RU: the numbers and flags it writes either as a number or as a text, the
/// times to live of a zone, the delegation signer lines and the list of domains.
/// </summary>
public sealed class RegRuReaderTests
{
    /// <summary>Parses a JSON text for a test.</summary>
    /// <param name="json">The text.</param>
    /// <returns>The root element; the document is left to the garbage collector, which a test may.</returns>
    private static JsonElement Parse(string json)
    {
        return JsonDocument.Parse(json).RootElement;
    }

    /// <summary>A number is read from a number and from a text, and nothing else is a number.</summary>
    [Fact]
    public void ReadInt_AcceptsANumberAndATextOfDigits()
    {
        var element = Parse("""{"a":5,"b":"7","c":"x","d":1.5,"e":null,"f":true}""");

        RegRuJson.ReadInt(element, "a").Should().Be(5);
        RegRuJson.ReadInt(element, "b").Should().Be(7);
        RegRuJson.ReadInt(element, "c").Should().BeNull();
        RegRuJson.ReadInt(element, "d").Should().BeNull();
        RegRuJson.ReadInt(element, "e").Should().BeNull();
        RegRuJson.ReadInt(element, "f").Should().BeNull();
        RegRuJson.ReadInt(element, "missing").Should().BeNull();
    }

    /// <summary>An amount is read from a number and from a text with a decimal point, in any culture.</summary>
    [Fact]
    public void ReadDecimal_AcceptsANumberAndATextWithADecimalPoint()
    {
        var element = Parse("""{"a":223,"b":"1905.50","c":"1 905","d":"12,5"}""");

        RegRuJson.ReadDecimal(element, "a").Should().Be(223m);
        RegRuJson.ReadDecimal(element, "b").Should().Be(1905.50m);
        RegRuJson.ReadDecimal(element, "c").Should().BeNull();
        RegRuJson.ReadDecimal(element, "d").Should().BeNull();
    }

    /// <summary>A flag is read from <c>1</c>, <c>"1"</c> and <c>true</c> and their opposites, and nothing else is a flag.</summary>
    [Fact]
    public void ReadFlag_AcceptsTheThreeWritings()
    {
        var element = Parse("""{"a":1,"b":"1","c":true,"d":0,"e":"0","f":false,"g":"yes","h":2}""");

        new[] { "a", "b", "c" }.Select(name => RegRuJson.ReadFlag(element, name)).Should().OnlyContain(flag => flag == true);
        new[] { "d", "e", "f" }.Select(name => RegRuJson.ReadFlag(element, name)).Should().OnlyContain(flag => flag == false);
        RegRuJson.ReadFlag(element, "g").Should().BeNull();
        RegRuJson.ReadFlag(element, "missing").Should().BeNull();
    }

    /// <summary>A body that is not JSON is not the API, and the parser's own message, which can quote it, is not passed on.</summary>
    [Fact]
    public void Parse_OfTextThatIsNotJson_ThrowsAFixedPhrase()
    {
        var act = () => RegRuJson.Parse("<html>secret page</html>");

        var thrown = act.Should().ThrowExactly<RegRuUnexpectedReplyException>().Which;
        thrown.Kind.Should().Be(RegRuUnexpectedKind.NotApi);
        thrown.Message.Should().NotContain("secret");
        thrown.InnerException.Should().BeNull();
    }

    /// <summary>A time to live is read in seconds, hours, days and weeks, and anything else is zero.</summary>
    /// <param name="text">The text of the zone.</param>
    /// <param name="seconds">The expected seconds.</param>
    [Theory]
    [InlineData("300", 300)]
    [InlineData("12h", 43200)]
    [InlineData("1d", 86400)]
    [InlineData("2W", 1209600)]
    [InlineData("1m", 0)]
    [InlineData("xd", 0)]
    [InlineData("d", 0)]
    [InlineData("-5", 0)]
    [InlineData("", 0)]
    [InlineData(null, 0)]
    public void Seconds_ReadsTheTimeToLiveOfAZone(string? text, int seconds)
    {
        RegRuZoneReader.Seconds(text).Should().Be(seconds);
    }

    /// <summary>A delegation signer line is read with its digest in upper case, split or not into groups.</summary>
    /// <param name="line">The line.</param>
    [Theory]
    [InlineData("example.com. IN DS 12345 13 2 49fd46e6c4b45c55")]
    [InlineData(". IN DS 12345 13 2 49FD46E6 C4B45C55")]
    [InlineData("example.com. 3600 IN ds 12345 13 2 49FD46E6C4B45C55")]
    public void TryParse_ReadsADelegationSignerLine(string line)
    {
        RegRuDnssecReader.TryParse(line, out var record).Should().BeTrue();

        record.Should().Be(new RegistrarDsRecord(12345, 13, 2, "49FD46E6C4B45C55"));
    }

    /// <summary>A line that is not a complete delegation signer record is not read.</summary>
    /// <param name="line">The line.</param>
    [Theory]
    [InlineData("")]
    [InlineData("example.com. IN DNSKEY 257 3 13 AwEAAc1B")]
    [InlineData("example.com. IN DS 12345 13 2")]
    [InlineData("example.com. IN DS x 13 2 49FD")]
    [InlineData("example.com. IN DS 70000 13 2 49FD")]
    [InlineData("example.com. IN DS 12345 13 2 not-hex")]
    public void TryParse_RefusesAnIncompleteLine(string line)
    {
        RegRuDnssecReader.TryParse(line, out _).Should().BeFalse();
    }

    /// <summary>A record is written as the line REG.RU takes for a key it passes to the parent zone.</summary>
    [Fact]
    public void Write_WritesTheLineOfADelegationSignerRecord()
    {
        var domain = RegRuDomainName.Parse("example.com").Present();

        RegRuDnssecReader.Write(domain, new RegistrarDsRecord(12345, 13, 2, "49FD")).Should()
            .Be("example.com. IN DS 12345 13 2 49FD");
    }

    /// <summary>The list reads a name that is written in Unicode into its ASCII form and the dates as UTC days.</summary>
    [Fact]
    public void ReadList_ReadsNamesAndDates()
    {
        var answer = Parse("""
            {"services":[
              {"dname":"Example.COM","state":"A","creation_date":"2024-03-15","expiration_date":"2027-03-15"},
              {"dname":"example.ru","state":"S"}]}
            """);

        var domains = RegRuDomainReader.ReadList(answer);

        domains.Should().HaveCount(2);
        domains[0].Should().Be(new RegRuDomain(
            "example.com",
            RegRuServiceState.Active,
            new DateTimeOffset(2024, 3, 15, 0, 0, 0, TimeSpan.Zero),
            new DateTimeOffset(2027, 3, 15, 0, 0, 0, TimeSpan.Zero)));
        domains[0].IsHeld.Should().BeTrue();
        domains[1].State.Should().Be(RegRuServiceState.Suspended);
        domains[1].IsHeld.Should().BeTrue();
        domains[1].ExpiresAt.Should().BeNull();
    }

    /// <summary>Every state letter of the service list is read, and a letter the plugin does not know is unknown.</summary>
    [Theory]
    [InlineData("N", RegRuServiceState.Inactive, false)]
    [InlineData("A", RegRuServiceState.Active, true)]
    [InlineData("S", RegRuServiceState.Suspended, true)]
    [InlineData("D", RegRuServiceState.Deleted, false)]
    [InlineData("O", RegRuServiceState.Transferred, false)]
    [InlineData("X", RegRuServiceState.Unknown, false)]
    public void ReadList_ReadsEveryStateLetter(string letter, RegRuServiceState state, bool held)
    {
        var answer = Parse($$"""{"services":[{"dname":"example.com","state":"{{letter}}"}]}""");

        var domain = RegRuDomainReader.ReadList(answer).Single();

        domain.State.Should().Be(state);
        domain.IsHeld.Should().Be(held);
    }

    /// <summary>A lookup reads a domain the account holds, and a deleted or moved service as not held.</summary>
    [Theory]
    [InlineData("A", true)]
    [InlineData("N", true)]
    [InlineData("D", false)]
    [InlineData("O", false)]
    public void ReadHeld_TreatsADeletedOrMovedServiceAsNotHeld(string letter, bool listed)
    {
        var answer = Parse($$"""{"services":[{"dname":"example.com","result":"success","state":"{{letter}}"}]}""");

        (RegRuDomainReader.ReadHeld(answer) is not null).Should().Be(listed);
    }

    /// <summary>Every status word of a transfer is read, and a word the plugin does not know is other.</summary>
    [Theory]
    [InlineData("pendingTransfer", RegRuTransferState.Pending)]
    [InlineData("pendingPayment", RegRuTransferState.PendingPayment)]
    [InlineData("pendingConfirmation", RegRuTransferState.PendingConfirmation)]
    [InlineData("authinfoError", RegRuTransferState.AuthCodeError)]
    [InlineData("clientTransferProhibited", RegRuTransferState.ClientTransferProhibited)]
    [InlineData("transferProhibited", RegRuTransferState.TransferProhibited)]
    [InlineData("transferError", RegRuTransferState.TransferError)]
    [InlineData("alreadyTransfered", RegRuTransferState.AlreadyTransferred)]
    [InlineData("notAvailable", RegRuTransferState.NotAvailable)]
    [InlineData("somethingNew", RegRuTransferState.Other)]
    public void ReadTransfer_ReadsEveryStatusWord(string word, RegRuTransferState state)
    {
        var answer = Parse($$"""{"domains":[{"dname":"a.com","result":"success","status":"{{word}}"}]}""");

        RegRuDomainReader.ReadTransfer(answer).Should().Be(state);
    }

    /// <summary>A domain REG.RU knows no transfer of has no transfer state.</summary>
    [Fact]
    public void ReadTransfer_OfADomainWithNoTransfer_IsNone()
    {
        var none = Parse("""{"domains":[{"dname":"a.com","result":"error","error_code":"DOMAIN_NOT_FOUND"}]}""");

        RegRuDomainReader.ReadTransfer(none).Should().BeNull();
    }

    /// <summary>
    /// The nameservers are read with the addresses REG.RU lists for the ones under the domain, which it writes as one
    /// text, a comma separated text or an array.
    /// </summary>
    [Fact]
    public void ReadNameservers_ReadsTheAddressesInEveryShape()
    {
        var answer = Parse($$"""
            {"domains":[{"dname":"a.com","result":"success","nss":[
              {"ns":"NS1.a.com","ip":"192.0.2.1"},
              {"ns":"ns2.a.com","ip":"192.0.2.2, 192.0.2.3"},
              {"ns":"ns3.a.com","ip":["192.0.2.4","2001:db8::4"]},
              {"ns":"ns4.example.test"}]}]}
            """);

        var read = RegRuNameserverReader.Read(answer);

        var hosts = read.Value.Present();
        hosts.Select(host => host.Name).Should().Equal("ns1.a.com", "ns2.a.com", "ns3.a.com", "ns4.example.test");
        hosts[0].Addresses.Should().Equal("192.0.2.1");
        hosts[1].Addresses.Should().Equal("192.0.2.2", "192.0.2.3");
        hosts[2].Addresses.Should().Equal("192.0.2.4", "2001:db8::4");
        hosts[3].Addresses.Should().BeEmpty();
    }

    /// <summary>A domain the account does not hold is a refusal of the read, and a nameserver with no name stops it.</summary>
    [Fact]
    public void ReadNameservers_OfAnUnknownDomainOrANamelessEntry()
    {
        var absent = Parse($$"""{"domains":[{"dname":"a.com","result":"error","error_code":"DOMAIN_NOT_FOUND"}]}""");
        var nameless = Parse($$"""{"domains":[{"dname":"a.com","result":"success","nss":[{"ip":"192.0.2.1"}]}]}""");

        RegRuNameserverReader.Read(absent).Outcome.Should().Be(RegRuOutcome.NotFound);
        var act = () => RegRuNameserverReader.Read(nameless);
        act.Should().ThrowExactly<RegRuUnexpectedReplyException>().Which.Kind.Should().Be(RegRuUnexpectedKind.UnreadableAnswer);
    }

    /// <summary>The batch results are told apart by their code, and a result with no code but a text is a refusal.</summary>
    [Fact]
    public void OutcomeOf_ReadsTheResultOfAnItem()
    {
        RegRuItems.OutcomeOf(Parse("""{"result":"success"}""")).Should().Be(RegRuOutcome.Accepted);
        RegRuItems.OutcomeOf(Parse("""{"result":"Available"}""")).Should().Be(RegRuOutcome.Accepted);
        RegRuItems.OutcomeOf(Parse("""{"dname":"a.com"}""")).Should().Be(RegRuOutcome.Accepted);
        RegRuItems.OutcomeOf(Parse("""{"result":"error","error_code":"DOMAIN_NOT_FOUND"}""")).Should().Be(RegRuOutcome.NotFound);
        RegRuItems.OutcomeOf(Parse("""{"result":"Something went wrong"}""")).Should().Be(RegRuOutcome.Declined);
    }

    /// <summary>An answer with no item for the call is not read as a success.</summary>
    [Fact]
    public void Single_OfAnAnswerWithNoItem_Throws()
    {
        var act = () => RegRuItems.Single(Parse("""{"domains":[]}"""), "domains");

        act.Should().ThrowExactly<RegRuUnexpectedReplyException>().Which.Kind.Should().Be(RegRuUnexpectedKind.UnreadableAnswer);
    }
}
