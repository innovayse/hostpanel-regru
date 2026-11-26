using System.Globalization;
using System.Text;
using System.Text.Json.Nodes;

namespace Innovayse.Hostpanel.Plugins.RegRu.Tests.Fixtures;

/// <summary>
/// A stand-in REG.API 2 that runs in the process. It keeps the domains of an invented account and the state each call
/// leaves behind, so a repeat meets what the first call did, as it does at the real service. It answers the way the
/// public test account of REG.RU was seen to answer: HTTP 200 with a <c>result</c> member, per-domain results inside the
/// answer of a batch function and an error code with a text that holds a domain name, which the plugin must never read.
/// </summary>
public sealed class StubRegRuServer : HttpMessageHandler
{
    /// <summary>The login of the invented account.</summary>
    public const string Username = "reseller-stub";

    /// <summary>The password of the invented account.</summary>
    public const string Password = "pw-secret-4417";

    /// <summary>The text every error carries; it names a domain and an address so a leak is visible.</summary>
    private const string ErrorText = "Problem with example.am for stub@example.test";

    /// <summary>What an order or a renewal costs the account, in roubles.</summary>
    private const decimal OrderPrice = 100m;

    /// <summary>The scripted replies by function, taken before the stand-in answers on its own.</summary>
    private readonly Dictionary<string, Queue<StubReply>> _scripts = [];

    /// <summary>The domains of the account by name.</summary>
    private readonly Dictionary<string, StubDomain> _domains = [];

    /// <summary>The status word of each transfer of a name the account does not hold yet.</summary>
    private readonly Dictionary<string, string> _transfers = [];

    /// <summary>Gets the requests the stand-in received, in order.</summary>
    public List<RecordedRequest> Requests { get; } = [];

    /// <summary>Gets the names the account bought or renewed, in order, one entry per charge.</summary>
    public List<string> Purchases { get; } = [];

    /// <summary>Gets or sets a value indicating whether the address of the caller is on the allow list of the account.</summary>
    public bool AddressAllowed { get; set; } = true;

    /// <summary>Gets or sets the state letter a new registration starts in.</summary>
    public string NewDomainState { get; set; } = "A";

    /// <summary>Gets or sets the prepaid balance of the account.</summary>
    public decimal Balance { get; set; } = 1500m;

    /// <summary>
    /// Gets or sets a value indicating whether <c>domain/cancel_transfer</c> is refused as a function for partner
    /// accounts only, as REG.RU lists it.
    /// </summary>
    public bool CancelNeedsPartner { get; set; }

    /// <summary>Gets or sets the body of the price list the stand-in answers.</summary>
    public string PricesJson { get; set; } =
        """{"currency":"RUR","prices":{"com":{"reg_price":"1905.00","renew_price":"2932.00","reg_min_period":1,"reg_max_period":10},"рф":{"reg_price":"199.00","renew_price":"1199.00","reg_min_period":1,"reg_max_period":1}}}""";

    /// <summary>Gets the domain of the account with a name, or <see langword="null"/> when it holds none.</summary>
    /// <param name="name">The name in its ASCII form.</param>
    /// <returns>The domain.</returns>
    public StubDomain? Find(string name)
    {
        return _domains.GetValueOrDefault(name);
    }

    /// <summary>Puts a domain into the account.</summary>
    /// <param name="name">The name in its ASCII form.</param>
    /// <returns>The domain, which the test may change further.</returns>
    public StubDomain AddDomain(string name)
    {
        var domain = new StubDomain { Name = name, UsesRegRuNameservers = true };
        domain.NameServers.AddRange(["ns1.reg.ru", "ns2.reg.ru"]);
        domain.Details = new JsonObject
        {
            ["o_first_name"] = "Ani",
            ["o_last_name"] = "Hakobyan",
            ["o_company"] = "Private Person",
            ["o_email"] = "ani@example.test",
            ["o_phone"] = "+374.10123456",
            ["o_addr"] = "1 Main St",
            ["o_city"] = "Yerevan",
            ["o_state"] = "Yerevan",
            ["o_postcode"] = "0010",
            ["o_country_code"] = "AM",
        };
        _domains[name] = domain;
        return domain;
    }

    /// <summary>Starts a transfer of a name that the account does not hold yet.</summary>
    /// <param name="name">The name in its ASCII form.</param>
    /// <param name="status">The status word <c>domain/get_transfer_status</c> answers for it.</param>
    public void StartTransfer(string name, string status = "pendingTransfer")
    {
        _transfers[name] = status;
    }

    /// <summary>Tells whether a transfer of a name is under way.</summary>
    /// <param name="name">The name in its ASCII form.</param>
    /// <returns><see langword="true"/> when the stand-in knows a transfer of the name.</returns>
    public bool HasTransfer(string name)
    {
        return _transfers.ContainsKey(name);
    }

    /// <summary>Reads the status word of a transfer.</summary>
    /// <param name="name">The name in its ASCII form.</param>
    /// <returns>The status word, or <see langword="null"/> when no transfer of the name is known.</returns>
    public string? TransferStatusOf(string name)
    {
        return _transfers.GetValueOrDefault(name);
    }

    /// <summary>Queues replies for a function; each call of it takes the next reply before the stand-in answers.</summary>
    /// <param name="function">The function, for example <c>domain/create</c>.</param>
    /// <param name="replies">The replies, in order.</param>
    public void Script(string function, params StubReply[] replies)
    {
        _scripts[function] = new Queue<StubReply>(replies);
    }

    /// <summary>Counts the requests the stand-in received for a function.</summary>
    /// <param name="function">The function.</param>
    /// <returns>The number of requests.</returns>
    public int Calls(string function)
    {
        return Requests.Count(request => request.Function == function);
    }

    /// <inheritdoc/>
    protected override async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        var body = request.Content is null ? string.Empty : await request.Content.ReadAsStringAsync(cancellationToken);
        var form = ParseForm(body);
        var url = request.RequestUri.Present();
        var function = url.AbsolutePath[(url.AbsolutePath.IndexOf("/regru2/", StringComparison.Ordinal) + "/regru2/".Length)..];
        var contentType = request.Content?.Headers.ContentType?.MediaType ?? string.Empty;
        Requests.Add(new RecordedRequest(request.Method.Method, url.ToString(), function, contentType, body, form));

        var reply = Scripted(function) ?? Answer(function, form);
        if (reply.Unreachable)
        {
            throw new HttpRequestException("The stand-in is down.");
        }

        return new HttpResponseMessage(reply.Status)
        {
            Content = new StringContent(reply.Body, Encoding.UTF8, reply.MediaType),
            RequestMessage = request,
        };
    }

    /// <summary>Builds a successful envelope.</summary>
    /// <param name="answer">The answer, or <see langword="null"/> for a function that returns none.</param>
    /// <returns>The reply.</returns>
    private static StubReply Success(JsonNode? answer)
    {
        var envelope = new JsonObject { ["result"] = "success", ["charset"] = "utf-8" };
        if (answer is not null)
        {
            envelope["answer"] = answer;
        }

        return StubReply.Ok(envelope.ToJsonString());
    }

    /// <summary>Builds the failure of a whole call.</summary>
    /// <param name="code">The error code.</param>
    /// <returns>The reply.</returns>
    private static StubReply Failure(string code)
    {
        var envelope = new JsonObject { ["result"] = "error", ["error_code"] = code, ["error_text"] = ErrorText };
        return StubReply.Ok(envelope.ToJsonString());
    }

    /// <summary>Builds a result item of a batch function: a success or an error with a code.</summary>
    /// <param name="name">The domain the item is for.</param>
    /// <param name="code">The error code, or <see langword="null"/> for a success.</param>
    /// <returns>The item.</returns>
    private static JsonObject Item(string name, string? code = null)
    {
        var item = new JsonObject { ["dname"] = name, ["service_id"] = 12345 };
        if (code is null)
        {
            item["result"] = "success";
            return item;
        }

        item["result"] = "error";
        item["error_code"] = code;
        item["error_text"] = ErrorText;
        return item;
    }

    /// <summary>Builds the answer of a batch function that names one domain.</summary>
    /// <param name="member">The array that holds the items.</param>
    /// <param name="item">The item.</param>
    /// <returns>The reply.</returns>
    private static StubReply Batch(string member, JsonObject item)
    {
        return Success(new JsonObject { [member] = new JsonArray(item) });
    }

    /// <summary>Reads a form body.</summary>
    /// <param name="body">The raw body.</param>
    /// <returns>The fields.</returns>
    private static Dictionary<string, string> ParseForm(string body)
    {
        var fields = new Dictionary<string, string>();
        foreach (var pair in body.Split('&', StringSplitOptions.RemoveEmptyEntries))
        {
            var parts = pair.Split('=', 2);
            var name = Uri.UnescapeDataString(parts[0].Replace('+', ' '));
            fields[name] = parts.Length > 1 ? Uri.UnescapeDataString(parts[1].Replace('+', ' ')) : string.Empty;
        }

        return fields;
    }

    /// <summary>Takes the next scripted reply of a function.</summary>
    /// <param name="function">The function.</param>
    /// <returns>The reply, or <see langword="null"/> when none is scripted.</returns>
    private StubReply? Scripted(string function)
    {
        return _scripts.TryGetValue(function, out var queue) && queue.Count > 0 ? queue.Dequeue() : null;
    }

    /// <summary>Answers a function the way the account would be answered.</summary>
    /// <param name="function">The function.</param>
    /// <param name="form">The fields of the request.</param>
    /// <returns>The reply.</returns>
    private StubReply Answer(string function, Dictionary<string, string> form)
    {
        if (form.GetValueOrDefault("username") != Username || form.GetValueOrDefault("password") != Password)
        {
            return Failure("PASSWORD_AUTH_FAILED");
        }

        if (!AddressAllowed)
        {
            return Failure("ACCESS_DENIED_FROM_IP");
        }

        var input = form.TryGetValue("input_data", out var json) ? JsonNode.Parse(json) : null;
        return function switch
        {
            "nop" => Success(new JsonObject { ["login"] = Username, ["user_id"] = 1 }),
            "user/get_balance" => Success(new JsonObject { ["currency"] = "RUR", ["prepay"] = Balance }),
            "domain/get_prices" => Success(JsonNode.Parse(PricesJson)?["prices"] is null
                ? null
                : JsonNode.Parse(PricesJson)),
            "domain/get_suggest" => Suggest(),
            "domain/check" => Check(input),
            "service/get_info" => Info(input),
            "service/get_list" => List(),
            "service/get_details" => Details(input),
            "domain/get_transfer_status" => TransferStatus(input),
            "domain/cancel_transfer" => CancelTransfer(input),
            "domain/set_new_authinfo" => NewAuthCode(input),
            "domain/get_nss" => Nameservers(input),
            "domain/register_ns" => RegisterHost(input),
            "domain/delete_ns" => DeleteHost(input),
            "domain/create" or "domain/transfer" => Order(function, input),
            "service/renew" => Renew(input),
            "domain/update_nss" => Change(input, domain => Replace(domain, input)),
            "domain/update_contacts" => Change(input, domain => Contacts(domain, input)),
            "domain/update_private_person_flag" => Change(input, domain => Privacy(domain, input)),
            "service/set_autorenew_flag" => AutoRenew(input),
            "zone/get_resource_records" => Zone(input),
            "zone/update_records" => UpdateZone(input),
            "dnssec/get_status" => DnssecStatus(input),
            "dnssec/get_records" => DnssecRecords(input),
            "dnssec/add_keys" => DnssecAdd(input),
            "dnssec/disable" => DnssecDisable(input),
            _ => Failure("NO_SUCH_COMMAND"),
        };
    }

    /// <summary>Reads the name of the one domain a batch call names.</summary>
    /// <param name="input">The parameters.</param>
    /// <returns>The name, or an empty text.</returns>
    private static string NameOf(JsonNode? input)
    {
        return input?["domains"]?[0]?["dname"]?.GetValue<string>() ?? input?["dname"]?.GetValue<string>() ?? string.Empty;
    }

    /// <summary>Answers the availability check.</summary>
    /// <param name="input">The parameters.</param>
    /// <returns>The reply.</returns>
    private StubReply Check(JsonNode? input)
    {
        var name = NameOf(input);
        var item = new JsonObject { ["dname"] = name };
        if (_domains.ContainsKey(name) || _transfers.ContainsKey(name))
        {
            item["result"] = "error";
            item["error_code"] = "DOMAIN_ALREADY_EXISTS";
            item["error_text"] = ErrorText;
        }
        else if (name.StartsWith("reserved.", StringComparison.Ordinal) || name.EndsWith(".zzz", StringComparison.Ordinal))
        {
            item["result"] = "error";
            item["error_code"] = name.EndsWith(".zzz", StringComparison.Ordinal) ? "TLD_DISABLED" : "DOMAIN_STOP_LIST";
            item["error_text"] = ErrorText;
        }
        else if (name.StartsWith("short.", StringComparison.Ordinal))
        {
            item["result"] = "error";
            item["error_code"] = "DOMAIN_INVALID_LENGTH";
            item["error_text"] = ErrorText;
        }
        else if (name.Contains('_', StringComparison.Ordinal) || !name.Contains('.', StringComparison.Ordinal))
        {
            item["result"] = "error";
            item["error_code"] = "INVALID_DOMAIN_NAME";
            item["error_text"] = ErrorText;
        }
        else
        {
            item["result"] = "Available";
            var premium = name.StartsWith("premium.", StringComparison.Ordinal);
            item["is_premium"] = premium ? 1 : 0;
            if (premium)
            {
                item["price"] = 60000;
                item["renew_price"] = 600;
                item["currency"] = "RUR";
            }
        }

        return Batch("domains", item);
    }

    /// <summary>Answers the suggestions.</summary>
    /// <returns>The reply.</returns>
    private static StubReply Suggest()
    {
        return Success(new JsonObject
        {
            ["suggestions"] = new JsonArray(
                new JsonObject { ["name"] = "CoffeeStroy", ["avail_in"] = new JsonArray("ru", "com") },
                new JsonObject { ["name"] = "Bad Name", ["avail_in"] = new JsonArray("ru") },
                new JsonObject { ["name"] = "CoffeePortal", ["avail_in"] = new JsonArray("ru") }),
        });
    }

    /// <summary>Builds the entry of a domain in the service list.</summary>
    /// <param name="domain">The domain.</param>
    /// <returns>The entry.</returns>
    private static JsonObject Entry(StubDomain domain)
    {
        var entry = Item(domain.Name);
        entry["servtype"] = "domain";
        entry["state"] = domain.State;
        entry["creation_date"] = domain.Created.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        if (domain.Expires is { } expires)
        {
            entry["expiration_date"] = expires.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        }

        return entry;
    }

    /// <summary>Answers the lookup of one service.</summary>
    /// <param name="input">The parameters.</param>
    /// <returns>The reply.</returns>
    private StubReply Info(JsonNode? input)
    {
        var name = NameOf(input);
        return Batch("services", _domains.TryGetValue(name, out var domain) ? Entry(domain) : Item(name, "DOMAIN_NOT_FOUND"));
    }

    /// <summary>Answers the list of the services of the account.</summary>
    /// <returns>The reply.</returns>
    private StubReply List()
    {
        var entries = new JsonArray();
        foreach (var domain in _domains.Values)
        {
            entries.Add(Entry(domain));
        }

        return Success(new JsonObject { ["services"] = entries });
    }

    /// <summary>Answers the details of one service.</summary>
    /// <param name="input">The parameters.</param>
    /// <returns>The reply.</returns>
    private StubReply Details(JsonNode? input)
    {
        var name = NameOf(input);
        if (!_domains.TryGetValue(name, out var domain))
        {
            return Batch("services", Item(name, "DOMAIN_NOT_FOUND"));
        }

        var item = Item(name);
        item["servtype"] = "domain";
        item["details"] = domain.Details?.DeepClone();
        return Batch("services", item);
    }

    /// <summary>Answers the state of a transfer.</summary>
    /// <param name="input">The parameters.</param>
    /// <returns>The reply.</returns>
    private StubReply TransferStatus(JsonNode? input)
    {
        var name = NameOf(input);
        if (!_transfers.ContainsKey(name))
        {
            return Batch("domains", Item(name, "DOMAIN_NOT_FOUND"));
        }

        var item = Item(name);
        item["status"] = _transfers[name];
        return Batch("domains", item);
    }

    /// <summary>Answers the cancelling of a transfer, which REG.RU lists for partner accounts only.</summary>
    /// <param name="input">The parameters.</param>
    /// <returns>The reply.</returns>
    private StubReply CancelTransfer(JsonNode? input)
    {
        if (CancelNeedsPartner)
        {
            return Failure("RESELLER_AUTH_FAILED");
        }

        var name = NameOf(input);
        if (!_transfers.Remove(name))
        {
            return Failure("DOMAIN_NOT_FOUND");
        }

        return Success(new JsonObject { ["dname"] = name, ["service_id"] = 12345 });
    }

    /// <summary>Answers the replacement of the authorization code, which REG.RU takes while the code is wrong.</summary>
    /// <param name="input">The parameters.</param>
    /// <returns>The reply.</returns>
    private StubReply NewAuthCode(JsonNode? input)
    {
        var name = NameOf(input);
        if (_transfers.GetValueOrDefault(name) != "authinfoError")
        {
            return Failure("NOT_A_TRANSFER_ORDER");
        }

        _transfers[name] = "pendingTransfer";
        return Success(new JsonObject { ["dname"] = name, ["service_id"] = "12345" });
    }

    /// <summary>Answers the read of the nameservers, with the addresses of the ones under the domain.</summary>
    /// <param name="input">The parameters.</param>
    /// <returns>The reply.</returns>
    private StubReply Nameservers(JsonNode? input)
    {
        var name = NameOf(input);
        if (!_domains.TryGetValue(name, out var domain))
        {
            return Batch("domains", Item(name, "DOMAIN_NOT_FOUND"));
        }

        var servers = new JsonArray();
        foreach (var server in domain.NameServers)
        {
            var entry = new JsonObject { ["ns"] = server };
            if (domain.NameServerAddresses.TryGetValue(server, out var addresses))
            {
                entry["ip"] = addresses.Count == 1 ? addresses[0] : new JsonArray([.. addresses.Select(address => (JsonNode)address)]);
            }

            servers.Add(entry);
        }

        var item = Item(name);
        item["nss"] = servers;
        return Batch("domains", item);
    }

    /// <summary>Answers the registration of a nameserver host under a domain.</summary>
    /// <param name="input">The parameters.</param>
    /// <returns>The reply.</returns>
    private StubReply RegisterHost(JsonNode? input)
    {
        var name = input?["domain_name"]?.GetValue<string>() ?? string.Empty;
        var host = input?["ns0"]?.GetValue<string>() ?? string.Empty;
        if (!_domains.TryGetValue(name, out var domain))
        {
            return Failure("DOMAIN_NOT_FOUND");
        }

        if (domain.Hosts.ContainsKey(host))
        {
            return Failure("PARAMETER_INCORRECT");
        }

        var addresses = (input?["ns0ip"]?.GetValue<string>() ?? string.Empty).Split(',', StringSplitOptions.RemoveEmptyEntries);
        domain.Hosts[host] = [.. addresses];
        return Success(new JsonObject { ["resp"] = new JsonObject { ["status"] = "success" } });
    }

    /// <summary>Answers the deletion of a nameserver host, or of one address of it, under a domain.</summary>
    /// <param name="input">The parameters.</param>
    /// <returns>The reply.</returns>
    private StubReply DeleteHost(JsonNode? input)
    {
        var name = input?["domain_name"]?.GetValue<string>() ?? string.Empty;
        var host = input?["ns0"]?.GetValue<string>() ?? string.Empty;
        if (!_domains.TryGetValue(name, out var domain))
        {
            return Failure("DOMAIN_NOT_FOUND");
        }

        if (!domain.Hosts.TryGetValue(host, out var addresses))
        {
            return Failure("PARAMETER_INCORRECT");
        }

        var address = input?["ns0ip"]?.GetValue<string>();
        if (address is null)
        {
            domain.Hosts.Remove(host);
        }
        else
        {
            addresses.Remove(address);
            if (addresses.Count == 0)
            {
                domain.Hosts.Remove(host);
            }
        }

        return Success(new JsonObject { ["resp"] = new JsonObject { ["status"] = "success" } });
    }

    /// <summary>Answers a registration or a transfer, charging the account.</summary>
    /// <param name="function">The function.</param>
    /// <param name="input">The parameters.</param>
    /// <returns>The reply.</returns>
    private StubReply Order(string function, JsonNode? input)
    {
        var name = input?["domain_name"]?.GetValue<string>() ?? string.Empty;
        if (_domains.ContainsKey(name))
        {
            return Failure("DOMAIN_ALREADY_EXISTS");
        }

        var contacts = input?["contacts"]?.AsObject();
        if (contacts is null || contacts.Count == 0)
        {
            return Failure("INVALID_CONTACTS");
        }

        if (Balance < OrderPrice)
        {
            return Failure("NOT_ENOUGH_MONEY");
        }

        Purchases.Add(name);
        if (function == "domain/transfer")
        {
            _transfers[name] = "pendingTransfer";
        }
        else
        {
            var domain = AddDomain(name);
            domain.State = NewDomainState;
            domain.Expires = domain.Created.AddYears(1);
            domain.Details = null;
            domain.NameServers.Clear();
            foreach (var pair in contacts)
            {
                domain.Contacts[pair.Key] = pair.Value?.GetValue<string>() ?? string.Empty;
            }
        }

        return Success(new JsonObject { ["dname"] = name, ["bill_id"] = 1234, ["payment"] = 100, ["pay_type"] = "prepay" });
    }

    /// <summary>Answers a renewal, charging the account and moving the expiry.</summary>
    /// <param name="input">The parameters.</param>
    /// <returns>The reply.</returns>
    private StubReply Renew(JsonNode? input)
    {
        var name = NameOf(input);
        if (!_domains.TryGetValue(name, out var domain))
        {
            return Success(new JsonObject
            {
                ["services"] = new JsonArray(Item(name, "DOMAIN_NOT_FOUND")),
                ["status"] = "only_bill_created",
            });
        }

        if (Balance < OrderPrice)
        {
            return Failure("NOT_ENOUGH_MONEY");
        }

        var years = input?["period"]?.GetValue<int>() ?? 0;
        domain.Expires = domain.Expires?.AddYears(years);
        Purchases.Add(name);
        return Success(new JsonObject
        {
            ["bill_id"] = 123456,
            ["currency"] = "RUR",
            ["period"] = years,
            ["services"] = new JsonArray(Item(name)),
            ["status"] = "renew_success",
        });
    }

    /// <summary>Applies a change to the domain a call names and answers its item.</summary>
    /// <param name="input">The parameters.</param>
    /// <param name="apply">The change.</param>
    /// <returns>The reply.</returns>
    private StubReply Change(JsonNode? input, Action<StubDomain> apply)
    {
        var name = NameOf(input);
        if (!_domains.TryGetValue(name, out var domain))
        {
            return Batch("domains", Item(name, "DOMAIN_NOT_FOUND"));
        }

        apply(domain);
        return Batch("domains", Item(name));
    }

    /// <summary>
    /// Replaces the nameservers of a domain with the ones a call carries, in the order of their field names, and the
    /// addresses of the ones that come with an address field.
    /// </summary>
    /// <param name="domain">The domain.</param>
    /// <param name="input">The parameters.</param>
    private static void Replace(StubDomain domain, JsonNode? input)
    {
        domain.NameServers.Clear();
        domain.NameServerAddresses.Clear();
        var nss = input?["nss"]?.AsObject();
        foreach (var field in new[] { "ns0", "ns1", "ns2", "ns3" })
        {
            if (nss?[field]?.GetValue<string>() is not { } server)
            {
                continue;
            }

            domain.NameServers.Add(server);
            if (nss[$"{field}ip"]?.GetValue<string>() is { } addresses)
            {
                domain.NameServerAddresses[server] = [.. addresses.Split(',', StringSplitOptions.RemoveEmptyEntries)];
            }
        }
    }

    /// <summary>Stores the contacts a call carries on the domain.</summary>
    /// <param name="domain">The domain.</param>
    /// <param name="input">The parameters.</param>
    private static void Contacts(StubDomain domain, JsonNode? input)
    {
        domain.Contacts.Clear();
        foreach (var pair in input?["contacts"]?.AsObject() ?? [])
        {
            domain.Contacts[pair.Key] = pair.Value?.GetValue<string>() ?? string.Empty;
        }
    }

    /// <summary>Stores the private person flag a call carries on the domain.</summary>
    /// <param name="domain">The domain.</param>
    /// <param name="input">The parameters.</param>
    private static void Privacy(StubDomain domain, JsonNode? input)
    {
        domain.PrivatePerson = input?["private_person_flag"]?.GetValue<int>() == 1;
    }

    /// <summary>Answers the switch of the automatic renewal, which has no per-domain result.</summary>
    /// <param name="input">The parameters.</param>
    /// <returns>The reply.</returns>
    private StubReply AutoRenew(JsonNode? input)
    {
        if (!_domains.TryGetValue(NameOf(input), out var domain))
        {
            return Failure("DOMAIN_NOT_FOUND");
        }

        domain.AutoRenew = input?["flag_value"]?.GetValue<int>() == 1;
        return Success(null);
    }

    /// <summary>Answers the read of a zone.</summary>
    /// <param name="input">The parameters.</param>
    /// <returns>The reply.</returns>
    private StubReply Zone(JsonNode? input)
    {
        var name = NameOf(input);
        if (!_domains.TryGetValue(name, out var domain))
        {
            return Batch("domains", Item(name, "DOMAIN_NOT_FOUND"));
        }

        if (domain.Records is null)
        {
            return Batch("domains", Item(name, "DOMAIN_IS_NOT_USE_REGRU_NSS"));
        }

        var rrs = new JsonArray();
        foreach (var record in domain.Records)
        {
            rrs.Add(new JsonObject
            {
                ["subname"] = record.Host,
                ["rectype"] = record.Type,
                ["state"] = "A",
                ["prio"] = (record.Priority ?? 0).ToString(CultureInfo.InvariantCulture),
                ["content"] = record.Value,
            });
        }

        var item = Item(name);
        item["rrs"] = rrs;
        item["soa"] = new JsonObject { ["ttl"] = domain.ZoneTtl, ["minimum_ttl"] = "12h" };
        return Batch("domains", item);
    }

    /// <summary>Answers a change of the zone, running its steps in order and stopping at the first that fails.</summary>
    /// <param name="input">The parameters.</param>
    /// <returns>The reply.</returns>
    private StubReply UpdateZone(JsonNode? input)
    {
        var name = NameOf(input);
        if (!_domains.TryGetValue(name, out var domain) || domain.Records is null)
        {
            return Batch("domains", Item(name, "DOMAIN_NOT_FOUND"));
        }

        var results = new JsonArray();
        var failed = false;
        foreach (var step in input?["action_list"]?.AsArray() ?? [])
        {
            var action = step?["action"]?.GetValue<string>() ?? string.Empty;
            var ok = !failed && Apply(domain.Records, action, step);
            failed |= !ok;
            results.Add(new JsonObject { ["action"] = action, ["result"] = ok ? "success" : "error" });
            if (!ok)
            {
                ((JsonObject)results[^1]!)["error_code"] = "INVALID_ACTION";
            }
        }

        var item = Item(name);
        item["action_list"] = results;
        return Batch("domains", item);
    }

    /// <summary>Applies one step of a change of the zone.</summary>
    /// <param name="records">The records of the zone.</param>
    /// <param name="action">The kind of the step.</param>
    /// <param name="step">The step.</param>
    /// <returns><see langword="true"/> when the step is one the stand-in knows.</returns>
    private static bool Apply(List<StubRecord> records, string action, JsonNode? step)
    {
        var host = step?["subdomain"]?.GetValue<string>() ?? step?["service"]?.GetValue<string>() ?? "@";
        var priority = step?["priority"]?.GetValue<int>();
        switch (action)
        {
            case "add_alias":
                records.Add(new StubRecord("A", host, step?["ipaddr"]?.GetValue<string>() ?? string.Empty, null));
                return true;
            case "add_aaaa":
                records.Add(new StubRecord("AAAA", host, step?["ipaddr"]?.GetValue<string>() ?? string.Empty, null));
                return true;
            case "add_cname":
                records.Add(new StubRecord("CNAME", host, step?["canonical_name"]?.GetValue<string>() ?? string.Empty, null));
                return true;
            case "add_mx":
                records.Add(new StubRecord("MX", host, step?["mail_server"]?.GetValue<string>() ?? string.Empty, priority));
                return true;
            case "add_txt":
                records.Add(new StubRecord("TXT", host, step?["text"]?.GetValue<string>() ?? string.Empty, null));
                return true;
            case "add_ns":
                records.Add(new StubRecord("NS", host, step?["dns_server"]?.GetValue<string>() ?? string.Empty, null));
                return true;
            case "add_srv":
                var srv = $"{step?["weight"]} {step?["port"]} {step?["target"]?.GetValue<string>()}";
                records.Add(new StubRecord("SRV", host, srv, priority));
                return true;
            case "add_caa":
                var caa = $"{step?["flags"]} {step?["tag"]?.GetValue<string>()} {step?["value"]?.GetValue<string>()}";
                records.Add(new StubRecord("CAA", host, caa, null));
                return true;
            case "remove_record":
                var type = step?["record_type"]?.GetValue<string>() ?? string.Empty;
                var content = step?["content"]?.GetValue<string>() ?? string.Empty;
                records.RemoveAll(record => record.Type == type && record.Host == host && record.Value == content
                    && (!"MX SRV".Contains(type, StringComparison.Ordinal) || record.Priority == priority));
                return true;
            default:
                return false;
        }
    }

    /// <summary>Answers the DNSSEC status of a domain.</summary>
    /// <param name="input">The parameters.</param>
    /// <returns>The reply.</returns>
    private StubReply DnssecStatus(JsonNode? input)
    {
        var name = NameOf(input);
        if (!_domains.TryGetValue(name, out var domain))
        {
            return Batch("domains", Item(name, "DOMAIN_NOT_FOUND"));
        }

        var item = Item(name);
        item["status"] = domain.DnssecStatus;
        return Batch("domains", item);
    }

    /// <summary>Answers the DNSSEC records of a domain.</summary>
    /// <param name="input">The parameters.</param>
    /// <returns>The reply.</returns>
    private StubReply DnssecRecords(JsonNode? input)
    {
        var name = NameOf(input);
        if (!_domains.TryGetValue(name, out var domain))
        {
            return Batch("domains", Item(name, "DOMAIN_NOT_FOUND"));
        }

        var records = new JsonArray();
        foreach (var line in domain.DsLines)
        {
            records.Add(new JsonObject { ["DNSKEY"] = ". 300 IN DNSKEY 257 3 13 AwEAAc1B", ["DS"] = line });
        }

        var item = Item(name);
        item["records"] = records;
        return Batch("domains", item);
    }

    /// <summary>Answers the passing of keys to the parent zone, which only a domain outside the nameservers of REG.RU takes.</summary>
    /// <param name="input">The parameters.</param>
    /// <returns>The reply.</returns>
    private StubReply DnssecAdd(JsonNode? input)
    {
        var name = NameOf(input);
        if (!_domains.TryGetValue(name, out var domain))
        {
            return Batch("domains", Item(name, "DOMAIN_NOT_FOUND"));
        }

        if (domain.UsesRegRuNameservers)
        {
            return Batch("domains", Item(name, "DOMAIN_USES_REGRU_NSS"));
        }

        domain.DsLines.Clear();
        foreach (var line in input?["domains"]?[0]?["records"]?.AsArray() ?? [])
        {
            domain.DsLines.Add(line?.GetValue<string>() ?? string.Empty);
        }

        domain.DnssecStatus = domain.DsLines.Count > 0 ? "enabled" : "disabled";
        return Batch("domains", Item(name));
    }

    /// <summary>Answers the switch that turns DNSSEC off.</summary>
    /// <param name="input">The parameters.</param>
    /// <returns>The reply.</returns>
    private StubReply DnssecDisable(JsonNode? input)
    {
        return Change(input, domain =>
        {
            domain.DsLines.Clear();
            domain.DnssecStatus = "disabled";
        });
    }
}
