using System.Security.Cryptography;
using System.Text;

namespace DotScout.Cli.Server;

public static class PipeNames
{
    public static string Get(string resolvedTargetPath) =>
        "dotscout-" + Convert.ToHexString(
            MD5.HashData(Encoding.UTF8.GetBytes(resolvedTargetPath)))[..8].ToLower();
}
