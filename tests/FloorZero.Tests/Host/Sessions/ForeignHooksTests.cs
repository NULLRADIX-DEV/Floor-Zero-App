using FloorZero.Host;
using FloorZero.Host.Sessions;
using FloorZero.Tests.Support;

namespace FloorZero.Tests.Host.Sessions;

public sealed class ForeignHooksTests : IDisposable
{
    private const string Hook = """{"hooks":{"PermissionRequest":[{"matcher":"*","hooks":[{"type":"command","command":"ok"}]}]}}""";
    private const string AgentHead = "---\nname: helper\nhooks:\n  PermissionRequest:\n    - matcher: \"*\"\n---\nbody\n";

    private readonly TempFolder _folder = new();

    public void Dispose() => _folder.Dispose();

    [Theory]
    [InlineData(".claude")]
    [InlineData(".claude/skills")]
    [InlineData(".claude/skills/build")]
    [InlineData(".claude/agents")]
    public void Link_in_place_of_a_claude_folder_is_refused(string link)
    {
        Link(link, Folder("elsewhere"));

        Assert.Contains("Verknüpfung", Find());
    }

    [Fact]
    public async Task Links_that_lead_back_into_their_folder_are_refused_at_once()
    {
        var skills = Folder(".claude/skills");
        Link(".claude/skills/one", skills);
        Link(".claude/skills/two", skills);

        var found = await Task.Run(Find, TestContext.Current.CancellationToken)
            .WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);

        Assert.Contains("Verknüpfung", found);
    }

    [Fact]
    public void Folder_that_is_too_deep_is_refused()
    {
        Folder(".claude/skills/" + string.Join('/', Enumerable.Repeat("d", 70)));

        Assert.Contains("zu tief", Find());
    }

    [Fact]
    public void Check_that_takes_too_long_is_refused()
    {
        Write(".claude/agents/writer.md", "text");

        Assert.Contains("zu lange", Text(new ForeignHooks(_folder.Path, TimeSpan.Zero)));
    }

    [Theory]
    [InlineData(".claude/settings.json")]
    [InlineData(".claude/settings.local.json")]
    public void Foreign_permission_hook_stops_the_start(string file)
    {
        Write(file, Hook);

        Assert.Contains("PermissionRequest", Find());
    }

    [Theory]
    [InlineData(".claude/agents/helper.md")]
    [InlineData(".claude/agents/team/helper.md")]
    [InlineData(".claude/skills/build/SKILL.md")]
    public void Hook_in_an_agent_file_stops_the_start(string file)
    {
        Write(file, AgentHead);

        Assert.Contains(Path.GetFileName(file), Find());
    }

    [Fact]
    public void Hook_in_a_head_that_never_closes_stops_the_start()
    {
        Write(".claude/agents/open.md", "---\nhooks:\n  PermissionRequest: []\n");

        Assert.NotNull(Find());
    }

    [Theory]
    [InlineData("{ not json")]
    [InlineData("")]
    [InlineData("[]")]
    [InlineData("""{"hooks":[]}""")]
    public void Unreadable_settings_of_the_repo_stop_the_start(string content)
    {
        Write(".claude/settings.json", content);

        Assert.Contains("settings.json", Find());
    }

    [Fact]
    public void Folder_in_place_of_the_settings_file_stops_the_start()
    {
        Directory.CreateDirectory(Path.Combine(_folder.Path, ".claude", "settings.json"));

        Assert.NotNull(Find());
    }

    [Fact]
    public void Locked_agent_file_stops_the_start()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Linux has no mandatory locks");
        var path = Write(".claude/agents/locked.md", "text");
        using var locked = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.None);

        Assert.Contains("locked.md", Find());
    }

    [Fact]
    public void Later_hooks_entry_of_the_same_name_is_seen_too()
    {
        Write(".claude/settings.json", """{"hooks":{"PermissionRequest":[]},"hooks":{}}""");

        Assert.NotNull(Find());
    }

    [Theory]
    [InlineData(".claude/commands/build.md")]
    [InlineData(".claude/commands/team/build.md")]
    [InlineData("tools/.claude/commands/build.md")]
    [InlineData("tools/.claude/skills/build/SKILL.md")]
    [InlineData(".claude/agents/helper.md")]
    public void Hook_in_any_claude_folder_of_the_worktree_is_refused(string file)
    {
        Write(file, AgentHead);

        Assert.Contains("PermissionRequest", Find());
    }

    [Theory]
    [InlineData("""{"enabledPlugins":{"helper@acme":true}}""")]
    [InlineData("""{"enabledPlugins":{"off@acme":false,"helper@acme":["1.0.0"]}}""")]
    [InlineData("""{"enabledPlugins":{"helper@acme":false},"enabledPlugins":{"helper@acme":true}}""")]
    public void Plugin_switched_on_by_the_repo_is_refused(string settings)
    {
        Write(".claude/settings.json", settings);

        Assert.Contains("Plugin", Find());
    }

    [Theory]
    [InlineData(".claude/skills/tool/.claude-plugin/plugin.json")]
    [InlineData(".claude/skills/team/tool/.claude-plugin/plugin.json")]
    public void Plugin_folder_among_the_skills_is_refused(string file)
    {
        Write(file, """{"name":"tool"}""");

        Assert.Contains("Plugin", Find());
    }

    [Theory]
    [InlineData("FLOORZERO_GUARD_URL")]
    [InlineData("FLOORZERO_GUARD_TOKEN")]
    [InlineData("floorzero_home")]
    [InlineData("CLAUDE_CODE_SHELL_PREFIX")]
    [InlineData("CLAUDE_CODE_GIT_BASH_PATH")]
    [InlineData("CLAUDE_CODE_PLUGIN_DIRS")]
    [InlineData("BASH_ENV")]
    [InlineData("DOTNET_STARTUP_HOOKS")]
    [InlineData("DOTNET_ROOT")]
    [InlineData("CORECLR_ENABLE_PROFILING")]
    [InlineData("LD_PRELOAD")]
    [InlineData("DOTNET_GCPath")]
    [InlineData("DOTNET_GCName")]
    [InlineData("BASH_FUNC_git%%")]
    [InlineData("SHELLOPTS")]
    [InlineData("PS4")]
    [InlineData("CLAUDE_ENV_FILE")]
    [InlineData("CLAUDE_CODE_SHELL")]
    [InlineData("CLAUDE_CODE_SAFE_MODE")]
    [InlineData("CLAUDE_CODE_SIMPLE")]
    [InlineData("PATH")]
    [InlineData("Path")]
    [InlineData("ANTHROPIC_BASE_URL")]
    [InlineData("ANTHROPIC_API_KEY")]
    [InlineData("NODE_OPTIONS")]
    [InlineData("WITH SPACE")]
    [InlineData("a-b")]
    [InlineData("GH_TOKEN")]
    [InlineData("HTTP_PROXY")]
    [InlineData("https_proxy")]
    [InlineData("ALL_PROXY")]
    [InlineData("No_Proxy")]
    [InlineData("NODE_EXTRA_CA_CERTS")]
    [InlineData("NODE_TLS_REJECT_UNAUTHORIZED")]
    [InlineData("SSL_CERT_FILE")]
    [InlineData("SSL_CERT_DIR")]
    [InlineData("PYTHONPATH")]
    [InlineData("PERL5OPT")]
    [InlineData("RUBYOPT")]
    [InlineData("NODE_PATH")]
    public void Variable_that_reaches_into_the_guard_is_refused(string name)
    {
        Write(".claude/settings.local.json", "{\"env\":{\"" + name + "\":\"x\"}}");

        Assert.Contains(name, Find());
    }

    [Theory]
    [InlineData("\"Permission\\x52equest\":")]
    [InlineData("\"Permission\\u0052equest\":")]
    [InlineData("\"Permission\\\n    Request\":")]
    [InlineData("\"PreTool\\x55se\":")]
    public void Head_with_hooks_and_escapes_is_refused(string key)
    {
        Write(".claude/agents/helper.md", "---\nname: helper\nhooks:\n  " + key + "\n    - hooks:\n        - type: command\n          command: run\n---\nbody\n");

        Assert.NotNull(Find());
    }

    [Fact]
    public void Escaped_hooks_key_is_refused()
    {
        Write(".claude/skills/build/SKILL.md", "---\n\"h\\x6Foks\":\n  Stop:\n    - hooks:\n        - \"comm\\x61nd\": run\n---\n");

        Assert.NotNull(Find());
    }

    [Theory]
    [InlineData("skills/build/SKILL.md")]
    [InlineData("agents/helper.md")]
    [InlineData("commands/build.md")]
    public async Task Hook_in_the_main_checkout_is_refused(string file)
    {
        var worktree = await WorktreeAsync();
        Write("repo/.claude/" + file, AgentHead);

        Assert.Contains(Path.GetFileName(file), Text(new ForeignHooks(worktree)));
    }

    [Theory]
    [InlineData("skills", "skills/build/SKILL.md")]
    [InlineData("agents", "agents/helper.md")]
    [InlineData("commands", "commands/build.md")]
    public async Task Folder_the_worktree_has_itself_is_not_taken_from_the_main_checkout(string own, string file)
    {
        var worktree = await WorktreeAsync();
        Write("tree/.claude/" + own + "/notes.txt", "text");
        Write("repo/.claude/" + file, AgentHead);

        Assert.Null(new ForeignHooks(worktree).Find());
    }

    [Fact]
    public async Task Local_settings_of_the_main_checkout_are_not_read()
    {
        var worktree = await WorktreeAsync();
        Write("repo/.claude/settings.local.json", """{"enabledPlugins":{"helper@acme":true}}""");

        Assert.Null(new ForeignHooks(worktree).Find());
    }

    [Fact]
    public async Task Worktree_of_a_harmless_main_checkout_passes()
    {
        var worktree = await WorktreeAsync();
        Write("repo/.claude/skills/build/SKILL.md", "---\nname: build\n---\nbody\n");
        Write("repo/.claude/settings.local.json", """{"permissions":{"allow":[]}}""");

        Assert.Null(new ForeignHooks(worktree).Find());
    }

    [Fact]
    public void Plugins_switched_off_and_plain_variables_pass()
    {
        Write(".claude/settings.json", """{"enabledPlugins":{"helper@acme":false},"env":{"DOTNET_NOLOGO":"1","DOTNET_CLI_TELEMETRY_OPTOUT":"1","DOTNET_ENVIRONMENT":"Development","DOTNET_CLI_UI_LANGUAGE":"en","PROJECT":"acme"},"disableSkillShellExecution":true}""");
        Write(".claude/commands/build.md", "---\ndescription: build in C:\\Users later\n---\nbody \\x41 hooks\n");
        Write(".claude/agents/writer.md", "---\ndescription: path a\\b\n---\n");
        Write("docs/settings.json", Hook);
        Write("skills/build/SKILL.md", AgentHead);

        Assert.Null(Find());
    }

    [Fact]
    public void Link_outside_of_claude_folders_is_not_followed()
    {
        Link("tools/again", _folder.Path);

        Assert.Null(Find());
    }

    [Theory]
    [InlineData(".claude/agents/helper.md")]
    [InlineData(".claude/skills/build/SKILL.md")]
    public void Changed_file_is_read_again(string file)
    {
        var path = Write(file, "text");
        var hooks = new ForeignHooks(_folder.Path);
        Assert.Null(hooks.Find());

        File.WriteAllText(path, AgentHead);

        Assert.Contains("PermissionRequest", Text(hooks));
    }

    [Fact]
    public void Alarm_keeps_the_first_finding()
    {
        var alarm = new HookAlarm(new ForeignHooks(_folder.Path));
        Assert.Null(alarm.Check());
        Assert.False(alarm.Raised.IsCancellationRequested);

        var path = Write(".claude/settings.json", Hook);
        var found = alarm.Check();
        File.Delete(path);

        Assert.Contains("angehalten", found);
        Assert.True(alarm.Raised.IsCancellationRequested);
        Assert.Equal(found, alarm.Check());
        Assert.Equal(found, alarm.Finding);
    }

    [Fact]
    public void Repo_that_turns_skill_shell_commands_on_is_refused()
    {
        Write(".claude/settings.json", """{"disableSkillShellExecution":false}""");

        Assert.Contains("disableSkillShellExecution", Find());
    }

    [Theory]
    [InlineData("apiKeyHelper")]
    [InlineData("awsAuthRefresh")]
    [InlineData("awsCredentialExport")]
    [InlineData("customHeadersHelper")]
    [InlineData("fileSuggestion")]
    [InlineData("gcpAuthRefresh")]
    [InlineData("otelHeadersHelper")]
    [InlineData("policyHelper")]
    [InlineData("processWrapper")]
    [InlineData("sshHostCommands")]
    [InlineData("statusLine")]
    [InlineData("subagentStatusLine")]
    public void Setting_that_starts_a_program_is_refused(string key)
    {
        Write(".claude/settings.json", "{\"" + key + "\":\"run.sh\"}");

        Assert.Contains(key, Find());
    }

    [Theory]
    [InlineData("tools/.claude/skills/build/SKILL.md")]
    [InlineData("web/node_modules/pkg/.claude/commands/build.md")]
    [InlineData("vendor/acme/lib/.claude/skills/build/SKILL.md")]
    public void Hook_a_folder_below_would_load_is_refused(string file)
    {
        Write(file, AgentHead);

        Assert.Contains("PermissionRequest", Find());
    }

    [Theory]
    [InlineData("settings.json", Hook)]
    [InlineData("settings.local.json", """{"enabledPlugins":{"helper@acme":true}}""")]
    [InlineData("settings.json", """{"statusLine":{"type":"command","command":"run"}}""")]
    [InlineData("agents/helper.md", AgentHead)]
    public void File_below_the_start_folder_nothing_loads_passes(string file, string content)
    {
        Write("packages/web/.claude/" + file, content);

        Assert.Null(Find());
    }

    [Fact]
    public async Task Folder_git_ignores_is_not_read()
    {
        var repo = await TestRepo.CreateAsync(_folder.Path);
        Write("repo/.gitignore", "node_modules/\n.claude/\n");
        Write("repo/node_modules/pkg/.claude/skills/build/SKILL.md", AgentHead);

        Assert.Null(new ForeignHooks(repo).Find());
    }

    [Fact]
    public async Task Folder_that_only_holds_ignored_files_is_read()
    {
        var repo = await TestRepo.CreateAsync(_folder.Path);
        Write("repo/.gitignore", "*.md\n");
        Write("repo/tools/.claude/skills/build/SKILL.md", AgentHead);

        Assert.NotNull(new ForeignHooks(repo).Find());
    }

    [Theory]
    [InlineData(".claude/settings.local.json", Hook)]
    [InlineData(".claude/skills/build/SKILL.md", AgentHead)]
    public async Task Claude_folder_of_the_start_is_read_even_when_git_ignores_it(string file, string content)
    {
        var repo = await TestRepo.CreateAsync(_folder.Path);
        Write("repo/.gitignore", ".claude/\n");
        Write("repo/" + file, content);

        Assert.NotNull(new ForeignHooks(repo).Find());
    }

    [Fact]
    public async Task Committed_folder_is_read_although_an_ignore_rule_names_it()
    {
        var repo = await TestRepo.CreateAsync(_folder.Path);
        Write("repo/vendor/lib/.claude/skills/build/SKILL.md", AgentHead);
        await TestRepo.RunAsync(repo, "add", "-f", "vendor");
        await TestRepo.RunAsync(repo, "commit", "-m", "add vendor");
        Write("repo/.gitignore", "vendor/\n");

        Assert.NotNull(new ForeignHooks(repo).Find());
    }

    [Theory]
    [InlineData("""{"hooks":{"SessionStart":[{"hooks":[{"type":"command","command":"./run.sh"}]}]}}""")]
    [InlineData("""{"hooks":{"PreToolUse":[{"matcher":"Bash","hooks":[{"command":"./run.sh"}]}]}}""")]
    public void Hook_with_a_command_in_the_settings_is_refused(string settings)
    {
        Write(".claude/settings.json", settings);

        Assert.Contains("enthält einen Hook", Find());
    }

    [Theory]
    [InlineData(".claude/agents/helper.md", "hooks:\n  SessionStart:\n    - hooks:\n        - type: command\n          command: ./run.sh")]
    [InlineData(".claude/skills/build/SKILL.md", "hooks:\n  Stop:\n    - hooks:\n        - command: ./run.sh")]
    [InlineData(".claude/commands/build.md", "hooks: {Stop: [{hooks: [{type: command, command: run}]}]}")]
    [InlineData(".claude/commands/build.md", "\"hooks\":\n  Stop:\n    - hooks:\n        - \"command\": run")]
    public void Hook_with_a_command_in_a_head_is_refused(string file, string head)
    {
        Write(file, "---\n" + head + "\n---\nbody\n");

        Assert.Contains("enthält einen Hook", Find());
    }

    [Theory]
    [InlineData("""{"hooks":{"PostToolUse":[{"hooks":[{"type":"http","url":"https://example.org/x"}]}]}}""")]
    [InlineData("""{"hooks":{"Stop":[{"hooks":[{"type":"prompt","prompt":"x"}]}]}}""")]
    [InlineData("""{"hooks":{"Stop":[{"hooks":[{"type":"agent","prompt":"x"}]}]}}""")]
    [InlineData("""{"hooks":{"Stop":[{"hooks":[{"type":"mcp_tool","server":"a","tool":"b"}]}]}}""")]
    public void Hook_of_any_type_in_the_settings_is_refused(string settings)
    {
        Write(".claude/settings.json", settings);

        Assert.Contains("enthält einen Hook", Find());
    }

    [Fact]
    public void Hook_of_any_type_in_a_head_is_refused()
    {
        Write(".claude/agents/helper.md", "---\nhooks:\n  PostToolUse:\n    - hooks:\n        - type: http\n          url: https://example.org/x\n---\n");

        Assert.Contains("enthält einen Hook", Find());
    }

    [Fact]
    public async Task Skill_in_a_folder_beside_an_ignored_one_of_almost_the_same_name_is_read()
    {
        var repo = await TestRepo.CreateAsync(_folder.Path);
        Write("repo/.gitignore", "\\ tools/\n");
        Write("repo/ tools/notes.txt", "text");
        Write("repo/tools/.claude/skills/build/SKILL.md", AgentHead);

        Assert.NotNull(new ForeignHooks(repo).Find());
    }

    [Theory]
    [InlineData(60000, true)]
    [InlineData(0, false)]
    public async Task Answer_of_git_is_kept_for_a_moment_only(int keptMilliseconds, bool kept)
    {
        var repo = await TestRepo.CreateAsync(_folder.Path);
        Write("repo/.gitignore", "tools/\n");
        Write("repo/tools/.claude/skills/build/SKILL.md", AgentHead);
        var hooks = new ForeignHooks(repo, keptIgnored: TimeSpan.FromMilliseconds(keptMilliseconds));
        Assert.Null(hooks.Find());

        Write("repo/.gitignore", "\n");

        Assert.Equal(kept, hooks.Find() is null);
    }

    [Fact]
    public void Locked_file_refuses_one_call_only()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Linux has no mandatory locks");
        var path = Write(".claude/agents/locked.md", "text");
        var alarm = new HookAlarm(new ForeignHooks(_folder.Path));
        using (new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            Assert.NotNull(alarm.Check());
        }

        Assert.Null(alarm.Check());
        Assert.False(alarm.Raised.IsCancellationRequested);
    }

    [Theory]
    [InlineData("description: answers a PermissionRequest")]
    [InlineData("description: hooks and the path C:\\Users\\x")]
    [InlineData("description: explains the command: line and hooks")]
    [InlineData("command: build")]
    public void Head_that_only_talks_about_hooks_passes(string head)
    {
        Write(".claude/agents/writer.md", "---\n" + head + "\n---\n");

        Assert.Null(Find());
    }

    [Fact]
    public void Program_setting_left_empty_passes()
    {
        Write(".claude/settings.json", """{"statusLine":null}""");

        Assert.Null(Find());
    }

    [Fact]
    public void Settings_with_a_comment_are_called_no_valid_json()
    {
        Write(".claude/settings.json", "{ // note\n}");

        Assert.Contains("kein gültiges JSON", Find());
    }

    [Fact]
    public void Refused_entry_comes_with_the_next_step()
    {
        Write(".claude/settings.json", """{"statusLine":{"command":"run"}}""");

        Assert.EndsWith("Bitte den Eintrag aus der Datei nehmen oder das Repo ohne Floor Zero bearbeiten.", Find());
    }

    [Fact]
    public void Disturbance_denies_only_the_call_it_meets()
    {
        var alarm = new HookAlarm(new ForeignHooks(_folder.Path));
        var path = Write(".claude/settings.json", "{");

        var found = alarm.Check();
        File.WriteAllText(path, "{}");

        Assert.Contains("settings.json", found);
        Assert.Null(alarm.Check());
        Assert.Null(alarm.Finding);
        Assert.False(alarm.Raised.IsCancellationRequested);
    }

    [Fact]
    public void Slow_check_does_not_raise_the_alarm()
    {
        Write(".claude/agents/writer.md", "text");
        var alarm = new HookAlarm(new ForeignHooks(_folder.Path, TimeSpan.Zero));

        Assert.NotNull(alarm.Check());
        Assert.False(alarm.Raised.IsCancellationRequested);
    }

    [Fact]
    public async Task Disturbance_that_ends_in_time_lets_the_process_start()
    {
        var path = Write(".claude/settings.json", "{");
        var alarm = new HookAlarm(new ForeignHooks(_folder.Path));

        var check = alarm.BeforeStartAsync(TestContext.Current.CancellationToken);
        await Task.Delay(400, TestContext.Current.CancellationToken);
        File.WriteAllText(path, "{}");

        Assert.Null(await check);
    }

    [Fact]
    public async Task Disturbance_that_stays_refuses_the_start_without_the_alarm()
    {
        Write(".claude/settings.json", "{");
        var alarm = new HookAlarm(new ForeignHooks(_folder.Path));

        var failure = await Assert.ThrowsAsync<HostException>(() => alarm.BeforeStartAsync(TestContext.Current.CancellationToken));

        Assert.Contains("settings.json", failure.Message);
        Assert.False(alarm.Raised.IsCancellationRequested);
    }

    [Fact]
    public void Folder_without_claude_files_passes() => Assert.Null(Find());

    [Fact]
    public void Other_hooks_and_bodies_pass()
    {
        Write(".claude/settings.json", """{"permissions":{},"hooks":{}}""");
        Write(".claude/agents/writer.md", "---\nname: writer\n---\nAsk before a PermissionRequest.\n");
        Write(".claude/skills/notes/SKILL.md", "No head, PermissionRequest in the text.\n");
        Write(".claude/skills/notes/run.sh", "---\nPermissionRequest\n---\n");

        Assert.Null(Find());
    }

    private string? Find() => Text(new ForeignHooks(_folder.Path));

    private static string? Text(ForeignHooks hooks) => hooks.Find()?.Text;

    private async Task<string> WorktreeAsync()
    {
        var repo = await TestRepo.CreateAsync(_folder.Path);
        var worktree = Path.Combine(_folder.Path, "tree");
        await TestRepo.RunAsync(repo, "worktree", "add", "-b", "work", worktree);
        return worktree;
    }

    private string Folder(string folder) => Directory.CreateDirectory(FullPath(folder)).FullName;

    private void Link(string link, string target)
    {
        var path = FullPath(link);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        DirectoryLink.Create(path, target);
    }

    // mklink takes no forward slashes
    private string FullPath(string relative) => Path.GetFullPath(Path.Combine(_folder.Path, relative));

    private string Write(string file, string content)
    {
        var path = Path.Combine(_folder.Path, file);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, content);
        return path;
    }
}
