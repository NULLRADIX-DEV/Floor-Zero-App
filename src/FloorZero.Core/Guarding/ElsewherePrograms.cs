namespace FloorZero.Core.Guarding;

// Every program that works somewhere else than in this folder, one table
internal static class ElsewherePrograms
{
    public static readonly HashSet<string> Cloud = Names(
        "az aws aws-cli gcloud fly flyctl heroku platform hcloud doctl eksctl gsutil bq oci linode-cli scw vercel netlify wrangler railway " +
        "render firebase supabase serverless sls sam cdk azd");
    public static readonly HashSet<string> Infrastructure = Names("terraform tofu pulumi terragrunt");
    public static readonly HashSet<string> Clusters = Names("kubectl oc");
    public static readonly HashSet<string> Machines = Names("vagrant lxc incus");
    public const string Charts = "helm";

    // They run a command there that the guard does not read. A word limits this to one of their commands
    public static readonly Dictionary<string, string?> Unread = new()
    {
        ["plink"] = null,
        ["mosh"] = null,
        ["autossh"] = null,
        ["sshpass"] = null,
        ["winrs"] = null,
        ["psexec"] = null,
        ["ansible"] = null,
        ["ansible-playbook"] = null,
        ["nsenter"] = null,
        ["tailscale"] = "ssh",
        ["vagrant"] = "ssh",
        ["lxc"] = "exec",
        ["incus"] = "exec",
        ["machinectl"] = "shell",
    };

    public static readonly HashSet<string> Others = Names(
        "ssh sftp scp pscp nerdctl at batch crontab schtasks systemd-run systemctl service nc ncat netcat socat telnet redis-cli mongo mongosh publish " +
        "enter-pssession new-pssession invoke-command invoke-cimmethod invoke-wmimethod register-scheduledtask start-job");

    // Kept last, it is built from the lists above
    public static readonly HashSet<string> All = [.. Cloud, .. Infrastructure, .. Clusters, Charts, .. Unread.Keys, .. Others];

    private static HashSet<string> Names(string names) => [.. names.Split(' ')];
}
