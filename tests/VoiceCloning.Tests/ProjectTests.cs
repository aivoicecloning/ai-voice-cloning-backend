using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;

namespace VoiceCloning.Tests;

public sealed class ProjectTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private readonly ApiClient _client = new(factory);

    [Fact]
    public async Task Projects_require_signing_in()
    {
        await _client.StartSessionAsync();

        Assert.Empty((await ListAsync()).AsArray());
        await ApiClient.AssertErrorAsync(
            await _client.Http.PostAsJsonAsync("api/projects", new { name = "Podcast" }), 401, "sign_in_required");
    }

    [Fact]
    public async Task Telegram_account_has_projects_too()
    {
        await _client.SignInWithTelegramAsync(3001);
        await CreateAsync("Podcast");

        Assert.Equal(2, (await ListAsync()).AsArray().Count);
    }

    [Fact]
    public async Task Everybody_has_one_default_project_that_goes_first()
    {
        await _client.SignInAsync();

        await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => ListAsync()));
        await CreateAsync("Podcast");
        var projects = (await ListAsync()).AsArray();

        Assert.Equal(["Default", "Podcast"], projects.Select(p => p!["name"]!.GetValue<string>()));
        Assert.True(projects[0]!["isDefault"]!.GetValue<bool>());
        var path = $"api/projects/{projects[0]!["id"]}";
        await ApiClient.AssertErrorAsync(await _client.Http.DeleteAsync(path), 409, "default_project");
        await ApiClient.AssertErrorAsync(
            await _client.Http.PutAsJsonAsync(path, new { name = "Other" }), 409, "default_project");
    }

    [Fact]
    public async Task Recordings_are_kept_apart_by_project()
    {
        await _client.SignInAsync();
        var voiceId = await _client.CreateVoiceAsync();
        var projectId = await CreateAsync("Podcast");
        var defaultId = (await ListAsync())[0]!["id"]!.GetValue<string>();

        await _client.CreateSpeechAsync(voiceId, "Goes to the default project");
        await _client.Http.PostAsJsonAsync(
            "api/speech", new { voiceId, text = "Goes to the podcast", allowExternal = false, projectId });

        Assert.Equal(["Goes to the default project"], await TextsOfAsync($"api/speech?projectId={defaultId}"));
        Assert.Equal(["Goes to the podcast"], await TextsOfAsync($"api/speech?projectId={projectId}"));
        Assert.Equal(["Goes to the default project"], await TextsOfAsync("api/speech"));
    }

    [Fact]
    public async Task A_project_gets_another_version_only_when_its_texts_or_recordings_change()
    {
        await _client.SignInAsync();
        var voiceId = await _client.CreateVoiceAsync();
        var projectId = await CreateAsync("Podcast");
        var path = $"api/projects/{projectId}";
        var version = "";
        async Task<bool> HasChangedAsync()
        {
            var last = version;
            version = (await ListAsync()).AsArray().Single(p => IdOf(p) == projectId)!["version"]!.GetValue<string>();
            return version != last;
        }

        await HasChangedAsync();
        await AddTextAsync(IdOf((await ListAsync())[0]), "In another project");
        await _client.Http.PutAsJsonAsync(path, new { name = "Radio" });
        Assert.False(await HasChangedAsync());

        var textId = await AddTextAsync(projectId, "Hello");
        Assert.True(await HasChangedAsync());
        await _client.Http.PutAsJsonAsync($"{path}/texts/{textId}/name", new { name = "Greeting" });
        Assert.True(await HasChangedAsync());
        var jobId = IdOf(await SpeakAsync(new { voiceId, text = "Hello", allowExternal = false, projectId, textId }));
        Assert.True(await HasChangedAsync());
        await _client.Http.PutAsJsonAsync($"api/speech/{jobId}/name", new { name = "Opening" });
        Assert.True(await HasChangedAsync());
        await _client.Http.DeleteAsync($"api/speech/{jobId}");
        Assert.True(await HasChangedAsync());
        await _client.Http.DeleteAsync($"{path}/texts/{textId}");
        Assert.True(await HasChangedAsync());
    }

    [Fact]
    public async Task Chosen_recordings_come_from_any_project_but_only_to_their_owner()
    {
        await _client.SignInAsync();
        var projectId = await CreateAsync("Podcast");
        var voiceId = await _client.CreateVoiceAsync();
        List<string> ids = [];
        foreach (var order in (object[])
            [
                new { voiceId, text = "First", allowExternal = false },
                new { voiceId, text = "Second", allowExternal = false, projectId },
                new { voiceId, text = "Third", allowExternal = false, projectId },
            ])
        {
            ids.Add(IdOf(await SpeakAsync(order)));
        }

        var path = $"api/speech?ids={ids[0]}&ids={ids[1]}";

        Assert.Equal(["Second", "First"], await TextsOfAsync(path));
        var stranger = new ApiClient(factory);
        await stranger.SignInAsync();
        Assert.Empty((await ApiClient.ReadAsync(await stranger.Http.GetAsync(path)))["items"]!.AsArray());
    }

    [Fact]
    public async Task Texts_are_only_saved_and_can_be_changed_merged_and_deleted()
    {
        await _client.SignInAsync();
        var projectId = await CreateAsync("Podcast");
        var balance = await _client.GetBalanceAsync();
        var first = await AddTextAsync(projectId, "  First  ");
        var second = await AddTextAsync(projectId, "Second");
        var third = await AddTextAsync(projectId, "Third");
        var path = $"api/projects/{projectId}/texts";

        await ApiClient.ReadAsync(await _client.Http.PutAsJsonAsync($"{path}/{second}", new { text = "Changed" }));
        await _client.Http.DeleteAsync($"{path}/{third}");
        // The order of the request does not matter: texts are joined as they were added.
        var merged = await ApiClient.ReadAsync(
            await _client.Http.PostAsJsonAsync($"{path}/merge", new { textIds = new[] { second, first } }));

        Assert.Equal("First\n\nChanged", merged["text"]!.GetValue<string>());
        Assert.Equal(["First\n\nChanged"], await SavedAsync(projectId));
        Assert.Equal(balance, await _client.GetBalanceAsync());
        Assert.Empty(await TextsOfAsync($"api/speech?projectId={projectId}"));
    }

    [Fact]
    public async Task Texts_that_are_too_long_together_stay_apart()
    {
        await _client.SignInAsync();
        var projectId = await CreateAsync("Podcast");
        string[] textIds = [await AddTextAsync(projectId, new string('a', 3000)), await AddTextAsync(projectId, new string('b', 3000))];

        await ApiClient.AssertErrorAsync(
            await _client.Http.PostAsJsonAsync($"api/projects/{projectId}/texts/merge", new { textIds }), 400, "text_too_long");

        Assert.Equal(2, (await SavedAsync(projectId)).Length);
    }

    [Fact]
    public async Task All_texts_are_voiced_at_once_even_when_there_are_many()
    {
        await _client.SignInAsync();
        var projectId = await CreateAsync("Podcast");
        var textIds = new List<string>();
        for (var index = 0; index < 8; index++)
        {
            textIds.Add(await AddTextAsync(projectId, $"Text {index}"));
        }

        var jobs = await ApiClient.ReadAsync(
            await VoiceAsync(projectId, await _client.CreateVoiceAsync(), [.. textIds]));
        foreach (var job in jobs.AsArray())
        {
            await _client.WaitUntilFinishedAsync(job!["id"]!.GetValue<string>());
        }

        Assert.Empty(await SavedAsync(projectId));
        Assert.Equal(8, (await TextsOfAsync($"api/speech?projectId={projectId}")).Length);
        Assert.Equal(3000 - 8 * "Text 0".Length, await _client.GetBalanceAsync());
    }

    [Fact]
    public async Task Repeated_clicks_do_not_voice_a_text_twice()
    {
        await _client.SignInAsync();
        var projectId = await CreateAsync("Podcast");
        var textId = await AddTextAsync(projectId, "Hello");
        var voiceId = await _client.CreateVoiceAsync();

        await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => VoiceAsync(projectId, voiceId, textId)));

        Assert.Single(await TextsOfAsync($"api/speech?projectId={projectId}"));
        Assert.Equal(3000 - "Hello".Length, await _client.GetBalanceAsync());
    }

    [Fact]
    public async Task Recordings_are_searched_by_words_and_voice_in_any_letter_case()
    {
        await _client.SignInAsync();
        var projectId = await CreateAsync("Podcast");
        var voiceId = await _client.CreateVoiceAsync();
        foreach (var text in (string[])["Привет, МИР", "Growth of 100%", "Growth of 1000"])
        {
            await SpeakAsync(new { voiceId, text, allowExternal = false, projectId });
        }

        await SpeakAsync(new { voiceId, text = "Мир in another project", allowExternal = false });
        var voiceName = (await AllTextsAsync(projectId))[0]!["recordings"]![0]!["voiceName"]!.GetValue<string>();
        Task<string[]> SearchAsync(string words) =>
            TextsOfAsync($"api/speech?projectId={projectId}&search={Uri.EscapeDataString(words)}");

        Assert.Equal(["Привет, МИР"], await SearchAsync(" мир "));
        // Special characters of the database are ordinary ones here.
        Assert.Equal(["Growth of 100%"], await SearchAsync("100%"));
        Assert.Empty(await SearchAsync("growth_of"));
        Assert.Equal(3, (await SearchAsync(voiceName.ToUpperInvariant())).Length);
        Assert.Equal(3, (await SearchAsync(" ")).Length);
    }

    [Fact]
    public async Task A_text_keeps_all_its_recordings()
    {
        await _client.SignInAsync();
        var projectId = await CreateAsync("Podcast");
        var voiceId = await _client.CreateVoiceAsync();
        var waitingId = await AddTextAsync(projectId, "Waits");

        var first = await SpeakAsync(new { voiceId, text = "Hello", allowExternal = false, projectId });
        var textId = first["textId"]!.GetValue<string>();
        // The same words belong to the same text, and a changed text stays the same one when it is named.
        Assert.Equal(textId, (await SpeakAsync(new { voiceId, text = " Hello ", allowExternal = false, projectId }))
            ["textId"]!.GetValue<string>());
        await SpeakAsync(new { voiceId, text = "Hello again", allowExternal = false, projectId, textId });

        var texts = await AllTextsAsync(projectId);
        Assert.Equal([waitingId, textId], texts.Select(IdOf));
        Assert.Equal("Hello again", texts[1]!["text"]!.GetValue<string>());
        Assert.Empty(texts[0]!["recordings"]!.AsArray());
        Assert.Equal(3, texts[1]!["recordings"]!.AsArray().Count);
        Assert.Equal(["Hello again", "Hello", "Hello"], await TextsOfAsync($"api/speech?textId={textId}"));
        Assert.Equal(["Waits"], await SavedAsync(projectId));
    }

    [Fact]
    public async Task A_name_of_a_text_does_not_change_its_words()
    {
        await _client.SignInAsync();
        var projectId = await CreateAsync("Podcast");
        var textId = await AddTextAsync(projectId, "Hello");
        Task<HttpResponseMessage> RenameAsync(ApiClient client, string name) =>
            client.Http.PutAsJsonAsync($"api/projects/{projectId}/texts/{textId}/name", new { name });
        async Task<(string?, string)> ShownAsync() => (await AllTextsAsync(projectId))[0] is { } text
            ? (text["name"]?.GetValue<string>(), text["text"]!.GetValue<string>())
            : default;

        Assert.Equal((null, "Hello"), await ShownAsync());
        await ApiClient.ReadAsync(await RenameAsync(_client, " Greeting "));
        Assert.Equal(("Greeting", "Hello"), await ShownAsync());

        // A program that knows nothing about names keeps them.
        await _client.Http.PutAsJsonAsync($"api/projects/{projectId}/texts/{textId}", new { text = "Hello again" });
        Assert.Equal(("Greeting", "Hello again"), await ShownAsync());

        Assert.Equal(HttpStatusCode.BadRequest, (await RenameAsync(_client, new string('a', 61))).StatusCode);
        var stranger = new ApiClient(factory);
        await stranger.SignInAsync();
        Assert.Equal(HttpStatusCode.NotFound, (await RenameAsync(stranger, "Mine")).StatusCode);
    }

    [Fact]
    public async Task Merged_texts_keep_the_recordings_of_all()
    {
        await _client.SignInAsync();
        var projectId = await CreateAsync("Podcast");
        var voiceId = await _client.CreateVoiceAsync();
        var path = $"api/projects/{projectId}/texts";
        List<string> textIds = [];
        foreach (var text in (string[])["First", "Second"])
        {
            textIds.Add((await SpeakAsync(new { voiceId, text, allowExternal = false, projectId }))
                ["textId"]!.GetValue<string>());
        }

        textIds.Add(await AddTextAsync(projectId, "Third"));
        await ApiClient.ReadAsync(await _client.Http.PostAsJsonAsync($"{path}/merge", new { textIds }));

        var merged = Assert.Single(await AllTextsAsync(projectId))!;
        Assert.Equal(textIds[0], IdOf(merged));
        Assert.Equal("First\n\nSecond\n\nThird", merged["text"]!.GetValue<string>());
        Assert.Equal(["Second", "First"], await TextsOfAsync($"api/speech?textId={textIds[0]}"));

        // Deleting the text deletes its recordings.
        var recordingId = IdOf(merged["recordings"]![0]);
        Assert.Equal(HttpStatusCode.NoContent, (await _client.Http.DeleteAsync($"{path}/{textIds[0]}")).StatusCode);
        await ApiClient.AssertErrorAsync(await _client.Http.GetAsync($"api/speech/{recordingId}"), 404, "not_found");
    }

    [Fact]
    public async Task Recordings_are_called_after_their_text_and_numbered_in_every_language()
    {
        await _client.SignInAsync();
        var projectId = await CreateAsync("Podcast");
        var voiceId = await _client.CreateVoiceAsync();
        var path = $"api/projects/{projectId}/texts";
        var textId = await AddTextAsync(projectId, "Hello");
        async Task<string> OrderAsync(string id, string text, string language)
        {
            var job = await SpeakAsync(new { voiceId, text, language, allowExternal = false, projectId, textId = id });
            Assert.Equal(text, job["title"]!.GetValue<string>());
            await _client.WaitUntilFinishedAsync(IdOf(job));
            return IdOf(job);
        }
        async Task<string[]> NamesAsync(string query = "") =>
            [.. (await ApiClient.ReadAsync(await _client.Http.GetAsync($"api/speech?projectId={projectId}{query}")))["items"]!
                .AsArray().Select(job => $"{job!["title"]}-{job["language"]}-{job["number"]}")];

        var first = await OrderAsync(textId, "Hello", "en");
        await OrderAsync(textId, "Hello", "en");
        await OrderAsync(textId, "Hello", "ru");
        Assert.Equal(["Hello-ru-1", "Hello-en-2", "Hello-en-1"], await NamesAsync());

        await _client.Http.PutAsJsonAsync($"{path}/{textId}/name", new { name = "Greeting" });
        await _client.Http.DeleteAsync($"api/speech/{first}");
        Assert.Equal(["Greeting-ru-1", "Greeting-en-2"], await NamesAsync());
        Assert.Equal(2, (await NamesAsync("&search=greet")).Length);

        var otherId = await AddTextAsync(projectId, "Bye");
        await OrderAsync(otherId, "Bye", "en");
        await ApiClient.ReadAsync(
            await _client.Http.PostAsJsonAsync($"{path}/merge", new { textIds = new[] { textId, otherId } }));
        Assert.Equal(["Greeting-en-3", "Greeting-ru-1", "Greeting-en-2"], await NamesAsync());
    }

    [Fact]
    public async Task A_recording_keeps_the_name_a_person_gave_it()
    {
        await _client.SignInAsync();
        var projectId = await CreateAsync("Podcast");
        var voiceId = await _client.CreateVoiceAsync();
        var texts = $"api/projects/{projectId}/texts";
        List<JsonNode> jobs = [];
        foreach (var text in (string[])["First", "Second"])
        {
            jobs.Add(await SpeakAsync(new { voiceId, text, allowExternal = false, projectId }));
        }

        Task<HttpResponseMessage> RenameAsync(ApiClient client, string name) =>
            client.Http.PutAsJsonAsync($"api/speech/{IdOf(jobs[1])}/name", new { name });
        async Task<string[]> NamesAsync(string query = "") =>
            [.. (await ApiClient.ReadAsync(await _client.Http.GetAsync($"api/speech?projectId={projectId}{query}")))["items"]!
                .AsArray().Select(job => job!["name"]?.GetValue<string>() ?? "")];

        Assert.Equal(["", ""], await NamesAsync());
        Assert.Equal("Opening", (await ApiClient.ReadAsync(await RenameAsync(_client, " Opening ")))["name"]!.GetValue<string>());

        var textIds = jobs.Select(job => job["textId"]!.GetValue<string>()).ToArray();
        await _client.Http.PutAsJsonAsync($"{texts}/{textIds[1]}/name", new { name = "Chapter" });
        await ApiClient.ReadAsync(await _client.Http.PostAsJsonAsync($"{texts}/merge", new { textIds }));
        Assert.Equal(["Opening", ""], await NamesAsync());
        Assert.Equal(["Opening"], await NamesAsync("&search=OPEN"));

        await ApiClient.ReadAsync(await RenameAsync(_client, new string('a', 100)));
        Assert.Equal(HttpStatusCode.BadRequest, (await RenameAsync(_client, new string('a', 101))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await RenameAsync(_client, " ")).StatusCode);
        var stranger = new ApiClient(factory);
        await stranger.SignInAsync();
        await ApiClient.AssertErrorAsync(await RenameAsync(stranger, "Mine"), 404, "not_found");
    }

    [Fact]
    public async Task Voiced_texts_are_voiced_again_only_on_request()
    {
        await _client.SignInAsync();
        var projectId = await CreateAsync("Podcast");
        var voiceId = await _client.CreateVoiceAsync();
        var textId = await AddTextAsync(projectId, "Hello");
        await ApiClient.ReadAsync(await VoiceAsync(projectId, voiceId, textId));

        await ApiClient.AssertErrorAsync(await VoiceAsync(projectId, voiceId, textId), 404, "not_found");
        await ApiClient.ReadAsync(await _client.Http.PostAsJsonAsync(
            $"api/projects/{projectId}/texts/voice",
            new { textIds = new[] { textId }, voiceId, allowExternal = false, again = true }));

        Assert.Equal(2, (await TextsOfAsync($"api/speech?textId={textId}")).Length);
    }

    [Fact]
    public async Task Nothing_is_voiced_when_tokens_are_not_enough_for_all()
    {
        await _client.SignInAsync();
        var projectId = await CreateAsync("Podcast");
        string[] textIds = [await AddTextAsync(projectId, new string('a', 2000)), await AddTextAsync(projectId, new string('b', 2000))];

        await ApiClient.AssertErrorAsync(
            await VoiceAsync(projectId, await _client.CreateVoiceAsync(), textIds), 402, "insufficient_tokens");

        Assert.Equal(2, (await SavedAsync(projectId)).Length);
        Assert.Equal(3000, await _client.GetBalanceAsync());
    }

    [Fact]
    public async Task Deleting_a_project_removes_its_recordings_and_texts()
    {
        await _client.SignInAsync();
        var projectId = await CreateAsync("Podcast");
        await AddTextAsync(projectId, "Saved");
        var textId = await AddTextAsync(projectId, "Voiced");
        var jobs = await ApiClient.ReadAsync(await VoiceAsync(projectId, await _client.CreateVoiceAsync(), textId));
        var jobId = jobs[0]!["id"]!.GetValue<string>();
        await _client.WaitUntilFinishedAsync(jobId);

        Assert.Equal(HttpStatusCode.NoContent, (await _client.Http.DeleteAsync($"api/projects/{projectId}")).StatusCode);

        Assert.Single((await ListAsync()).AsArray());
        await ApiClient.AssertErrorAsync(await _client.Http.GetAsync($"api/speech/{jobId}"), 404, "not_found");
    }

    [Fact]
    public async Task Other_people_cannot_reach_a_project()
    {
        await _client.SignInAsync();
        var projectId = await CreateAsync("Secret");
        var stranger = new ApiClient(factory);
        await stranger.SignInAsync();
        var path = $"api/projects/{projectId}";

        await ApiClient.AssertErrorAsync(await stranger.Http.GetAsync($"{path}/texts"), 404, "not_found");
        var secretId = await AddTextAsync(projectId, "Secret");
        await ApiClient.AssertErrorAsync(
            await stranger.Http.PostAsJsonAsync("api/speech", new
            {
                voiceId = await stranger.CreateVoiceAsync(), text = "Hi", allowExternal = false, textId = secretId,
            }), 404, "not_found");
        Assert.Empty(await stranger.Http.GetFromJsonAsync<JsonNode>($"api/speech?textId={secretId}") is { } page
            ? page["items"]!.AsArray() : []);
        await ApiClient.AssertErrorAsync(
            await stranger.Http.PostAsJsonAsync($"{path}/texts", new { text = "Hi" }), 404, "not_found");
        await ApiClient.AssertErrorAsync(await stranger.Http.DeleteAsync(path), 404, "not_found");
        await ApiClient.AssertErrorAsync(
            await stranger.Http.PostAsJsonAsync("api/speech", new
            {
                voiceId = await stranger.CreateVoiceAsync(), text = "Hi", allowExternal = false, projectId,
            }), 404, "not_found");
    }

    [Fact]
    public async Task Deleting_the_account_removes_projects()
    {
        await _client.SignInAsync("leaver");
        await AddTextAsync(await CreateAsync("Podcast"), "Saved");

        await _client.Http.DeleteAsync("api/session/account");
        await _client.SignInAsync("leaver");

        Assert.Single((await ListAsync()).AsArray());
    }

    private async Task<JsonNode> ListAsync() => await ApiClient.ReadAsync(await _client.Http.GetAsync("api/projects"));

    private async Task<string> CreateAsync(string name) => (await ApiClient.ReadAsync(
        await _client.Http.PostAsJsonAsync("api/projects", new { name })))["id"]!.GetValue<string>();

    private async Task<string> AddTextAsync(string projectId, string text) => (await ApiClient.ReadAsync(
        await _client.Http.PostAsJsonAsync($"api/projects/{projectId}/texts", new { text })))["id"]!.GetValue<string>();

    private Task<HttpResponseMessage> VoiceAsync(string projectId, string voiceId, params string[] textIds) =>
        _client.Http.PostAsJsonAsync(
            $"api/projects/{projectId}/texts/voice", new { textIds, voiceId, allowExternal = false });

    /// <summary>Waits until the recording is ready.</summary>
    private async Task<JsonNode> SpeakAsync(object order) => await _client.WaitUntilFinishedAsync(
        IdOf(await ApiClient.ReadAsync(await _client.Http.PostAsJsonAsync("api/speech", order))));

    private async Task<JsonArray> AllTextsAsync(string projectId) => (await ApiClient.ReadAsync(
        await _client.Http.GetAsync($"api/projects/{projectId}/texts?all=true"))).AsArray();

    private static string IdOf(JsonNode? node) => node!["id"]!.GetValue<string>();

    private async Task<string[]> SavedAsync(string projectId) =>
        [.. (await ApiClient.ReadAsync(await _client.Http.GetAsync($"api/projects/{projectId}/texts"))).AsArray()
            .Select(item => item!["text"]!.GetValue<string>())];

    private async Task<string[]> TextsOfAsync(string path) =>
        [.. (await ApiClient.ReadAsync(await _client.Http.GetAsync(path)))["items"]!.AsArray()
            .Select(item => item!["text"]!.GetValue<string>())];
}
