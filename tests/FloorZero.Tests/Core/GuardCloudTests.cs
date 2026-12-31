using FloorZero.Core.Guarding;
using FloorZero.Tests.Support;

namespace FloorZero.Tests.Core;

public sealed class GuardCloudTests : IDisposable
{
    private readonly GuardWorld _world = new();

    public void Dispose() => _world.Dispose();

    [Theory]
    [InlineData("az vm create -n a", "spend", "Dieser Aufruf kann in der Cloud etwas mieten oder ändern, das Geld kostet.")]
    [InlineData("gcloud projects delete p", "delete", "In der Cloud oder im Cluster wird etwas gelöscht.")]
    [InlineData("kubectl delete pod a", "delete", "In der Cloud oder im Cluster wird etwas gelöscht.")]
    [InlineData("docker system prune", "delete", "Docker löscht unbenutzte Daten.")]
    [InlineData("ssh web1 'rm -rf /srv'", "delete", "Rekursives Löschen auf einem anderen Rechner oder im Container.")]
    [InlineData("plink web1 ls", "delete", "Auf einem anderen Rechner läuft ein Befehl, den der Wächter nicht lesen kann.")]
    public void The_ceo_is_asked_what_would_happen(string command, string rule, string reason)
    {
        var decision = _world.Decide("Bash", command);

        Assert.Equal((Verdict.AskCeo, rule, reason), (decision.Verdict, decision.Rule, decision.Reason));
    }

    [Theory]
    [InlineData("gcloud app deploy --version v1", "spend")]
    [InlineData("aws apigatewayv2 create-api --name a --version v1", "spend")]
    [InlineData("az ml model create --name x --version 1", "spend")]
    [InlineData("hcloud server create --name a", "spend")]
    [InlineData("doctl compute droplet create a", "spend")]
    [InlineData("eksctl create cluster", "spend")]
    [InlineData("terragrunt apply", "spend")]
    [InlineData("terragrunt run-all apply", "spend")]
    [InlineData("npx cdk deploy", "spend")]
    [InlineData("npx serverless deploy", "spend")]
    [InlineData("npx vercel --prod", "spend")]
    [InlineData("vercel", "spend")]
    [InlineData("npx wrangler deploy", "spend")]
    [InlineData("docker run amazon/aws-cli ec2 run-instances", "spend")]
    [InlineData("gsutil cp a gs://b/", "spend")]
    [InlineData("gh codespace create", "spend")]
    [InlineData("kubectl -v 6 frobnicate pod", "spend")]
    [InlineData("helm --unknown-flag x", "spend")]
    [InlineData("kubectl delete pod a --version", "delete")]
    [InlineData("helm --kube-context prod uninstall a", "delete")]
    [InlineData("kubectl -v 6 delete pod a", "delete")]
    [InlineData("kubectl --as admin delete pod a", "delete")]
    [InlineData("kubectl --request-timeout 5s delete pod a", "delete")]
    [InlineData("kubectl --unknown x delete pod a", "delete")]
    [InlineData("kubectl -v 6 exec pod -- rm -rf /data", "delete")]
    [InlineData("hcloud server delete a", "delete")]
    [InlineData("doctl compute droplet delete a", "delete")]
    [InlineData("gsutil rm -r gs://b", "delete")]
    [InlineData("bq rm -f d.t", "delete")]
    [InlineData("terragrunt destroy", "delete")]
    [InlineData("terragrunt run-all destroy", "delete")]
    [InlineData("npx cdk destroy", "delete")]
    [InlineData("rsync -a --delete src/ host:/srv/", "delete")]
    [InlineData("rsync -a --delete-after src/ user@host:/srv/", "delete")]
    [InlineData("rsync -a --remove-source-files src/ host:/srv/", "delete")]
    public void The_ceo_is_asked_about_it(string command, string rule) =>
        Assert.Equal((Verdict.AskCeo, rule), (_world.Decide("Bash", command).Verdict, _world.Decide("Bash", command).Rule));

    [Theory]
    [InlineData("gcloud --version")]
    [InlineData("aws --version")]
    [InlineData("helm --kube-context prod list")]
    [InlineData("kubectl -v 6 get pods")]
    [InlineData("kubectl --as admin describe pod a")]
    [InlineData("hcloud server list")]
    [InlineData("gsutil ls")]
    [InlineData("cdk synth")]
    [InlineData("sam build")]
    [InlineData("sam local invoke")]
    [InlineData("vercel dev")]
    [InlineData("firebase emulators:start")]
    [InlineData("netlify build")]
    [InlineData("terragrunt plan")]
    [InlineData("rsync -a src/ host:/srv/")]
    [InlineData("docker run amazon/aws-cli s3 ls")]
    [InlineData("helm version")]
    public void Looking_and_local_work_pass(string command) => GuardAssert.Rule(_world, "Bash", command, "default");

    [Theory]
    [InlineData("mcp__shell__start", """{"command":"az vm create -n a"}""", "spend")]
    [InlineData("mcp__shell__run", """{"command":"aws","args":["s3","rm","s3://b"]}""", "delete")]
    public void Cloud_calls_of_other_tools_are_asked(string tool, string input, string rule) => GuardAssert.Rule(_world, tool, input, rule);
}
