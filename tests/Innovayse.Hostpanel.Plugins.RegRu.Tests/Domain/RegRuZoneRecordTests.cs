using Innovayse.Hostpanel.Plugins.RegRu.Domain;

namespace Innovayse.Hostpanel.Plugins.RegRu.Tests.Domain;

/// <summary>
/// The record of a zone: which two records are the same one, when a record can be written, and how the value of an SRV
/// and a CAA record is split into the parts REG.RU takes.
/// </summary>
public sealed class RegRuZoneRecordTests
{
    /// <summary>Two records are the same one when type, host and value agree, whatever the case of type and host.</summary>
    [Fact]
    public void IsSameRecord_IgnoresTheCaseOfTheTypeAndTheHost()
    {
        var record = new RegRuZoneRecord("A", "www", "192.0.2.1", null);

        record.IsSameRecord(new RegRuZoneRecord("a", "WWW", "192.0.2.1", null)).Should().BeTrue();
        record.IsSameRecord(new RegRuZoneRecord("A", "www", "192.0.2.2", null)).Should().BeFalse();
        record.IsSameRecord(new RegRuZoneRecord("A", "mail", "192.0.2.1", null)).Should().BeFalse();
    }

    /// <summary>A text value is compared as it stands, because its case is part of it.</summary>
    [Fact]
    public void IsSameRecord_ComparesTheValueExactly()
    {
        new RegRuZoneRecord("TXT", "@", "v=spf1 -all", null)
            .IsSameRecord(new RegRuZoneRecord("TXT", "@", "V=SPF1 -ALL", null)).Should().BeFalse();
    }

    /// <summary>The priority tells two MX records apart, and is ignored for a type that has none.</summary>
    [Fact]
    public void IsSameRecord_ComparesThePriorityOnlyForATypeThatHasOne()
    {
        new RegRuZoneRecord("MX", "@", "mail.example.test", 10)
            .IsSameRecord(new RegRuZoneRecord("MX", "@", "mail.example.test", 20)).Should().BeFalse();
        new RegRuZoneRecord("A", "@", "192.0.2.1", null)
            .IsSameRecord(new RegRuZoneRecord("A", "@", "192.0.2.1", 5)).Should().BeTrue();
    }

    /// <summary>A record with a type, a host and a value is valid, and MX and SRV records also need a priority.</summary>
    [Fact]
    public void IsValid_NeedsTheMembersOfItsType()
    {
        new RegRuZoneRecord("A", "www", "192.0.2.1", null).IsValid().Should().BeTrue();
        new RegRuZoneRecord("A", " ", "192.0.2.1", null).IsValid().Should().BeFalse();
        new RegRuZoneRecord("A", "www", string.Empty, null).IsValid().Should().BeFalse();
        new RegRuZoneRecord("MX", "@", "mail.example.test", null).IsValid().Should().BeFalse();
        new RegRuZoneRecord("MX", "@", "mail.example.test", -1).IsValid().Should().BeFalse();
        new RegRuZoneRecord("MX", "@", "mail.example.test", 0).IsValid().Should().BeTrue();
    }

    /// <summary>An SRV record is valid only when its value holds weight, port and target.</summary>
    [Fact]
    public void IsValid_ForAnSrvRecord_NeedsWeightPortAndTarget()
    {
        new RegRuZoneRecord("SRV", "_sip._udp", "5 5060 sip.example.test", 10).IsValid().Should().BeTrue();
        new RegRuZoneRecord("SRV", "_sip._udp", "sip.example.test", 10).IsValid().Should().BeFalse();
        new RegRuZoneRecord("SRV", "_sip._udp", "five 5060 sip.example.test", 10).IsValid().Should().BeFalse();
    }

    /// <summary>A CAA record is valid only when its value holds flags, tag and value.</summary>
    [Fact]
    public void IsValid_ForACaaRecord_NeedsFlagsTagAndValue()
    {
        new RegRuZoneRecord("CAA", "@", "0 issue \"letsencrypt.org\"", null).IsValid().Should().BeTrue();
        new RegRuZoneRecord("CAA", "@", "issue letsencrypt.org", null).IsValid().Should().BeFalse();
    }

    /// <summary>The value of an SRV record is split into its three parts.</summary>
    [Fact]
    public void TryReadSrv_SplitsTheValue()
    {
        RegRuRecordValues.TryReadSrv("5 5060 sip.example.test", out var weight, out var port, out var target)
            .Should().BeTrue();

        weight.Should().Be(5);
        port.Should().Be(5060);
        target.Should().Be("sip.example.test");
    }

    /// <summary>The value of a CAA record is split into its flags, its tag and its value without the quotes.</summary>
    [Fact]
    public void TryReadCaa_SplitsTheValueAndDropsTheQuotes()
    {
        RegRuRecordValues.TryReadCaa("128 issuewild \"ca.example.test; policy=ev\"", out var flags, out var tag, out var value)
            .Should().BeTrue();

        flags.Should().Be(128);
        tag.Should().Be("issuewild");
        value.Should().Be("ca.example.test; policy=ev");
    }

    /// <summary>The record types that carry a priority are MX and SRV.</summary>
    [Fact]
    public void HasPriority_IsTrueForMxAndSrvOnly()
    {
        RegRuRecordTypes.HasPriority("mx").Should().BeTrue();
        RegRuRecordTypes.HasPriority("SRV").Should().BeTrue();
        RegRuRecordTypes.HasPriority("TXT").Should().BeFalse();
    }
}
