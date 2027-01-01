/*
 * Copyright (c) 2026-2027 GraphDefined GmbH <achim.friedland@graphdefined.com>
 * This file is part of LogServerCLI <https://github.com/OpenChargingCloud/LogServerCLI>
 *
 * Licensed under the Affero GPL license, Version 3.0 (the "License");
 * you may not use this file except in compliance with the License.
 * You may obtain a copy of the License at
 *
 *     http://www.gnu.org/licenses/agpl.html
 *
 * Unless required by applicable law or agreed to in writing, software
 * distributed under the License is distributed on an "AS IS" BASIS,
 * WITHOUT WARRANTIES OR CONDITIONS OF ANY KIND, either express or implied.
 * See the License for the specific language governing permissions and
 * limitations under the License.
 */

#region Usings

using System.Diagnostics;

using cloud.charging.open.protocols.WWCP.Node;
using cloud.charging.open.protocols.WWCP.Node.CommandLine;

#endregion

namespace cloud.charging.open.LogServer.CLI.Tests
{

    /// <summary>
    /// The command line of LogServerCLI: its switches, what it refuses (for a
    /// start and when writing a systemd unit or socket), and that
    /// deploy/logservercli.service stays byte-for-byte what --systemd-unit writes.
    /// </summary>
    [TestFixture]
    public class CommandLineTests
    {

        private static (Int32? ExitCode, String Output, String Error, Program.ParsedSwitches Switches) Run(params String[] Arguments)
        {
            using var stdout = new StringWriter();
            using var stderr = new StringWriter();
            var code         = Program.ParseCommandLine(Arguments, out _, out var switches, stdout, stderr);
            return (code, stdout.ToString(), stderr.ToString(), switches);
        }


        [Test]
        public void Help_ExitsZero_AndDescribesEveryLogServerSwitch()
        {

            var (code, output, error, _) = Run("--help");

            Assert.Multiple(() => {
                Assert.That(code,   Is.EqualTo(0));
                Assert.That(error,  Is.Empty);
                Assert.That(output, Does.Contain("--upload-port"));
                Assert.That(output, Does.Contain("--upload-listen"));
                Assert.That(output, Does.Contain("--upload-https"));
                Assert.That(output, Does.Contain("--upload-mtls"));
                Assert.That(output, Does.Contain("--upload-mtls-optional"));
                Assert.That(output, Does.Contain("--upload-url"));
                Assert.That(output, Does.Contain("--uploads"));
                Assert.That(output, Does.Contain("--max-file-size"));
                Assert.That(output, Does.Contain("--max-total-size"));
                Assert.That(output, Does.Contain("--retention-days"));
                Assert.That(output, Does.Contain("--evict-oldest"));
            });

        }

        [Test]
        public void ValidSwitches_OverlayLogServerSettings()
        {

            var (code, _, error, switches) = Run("--upload-port",       "9443",
                                                 "--upload-listen",     "127.0.0.1",
                                                 "--upload-https",
                                                 "--upload-mtls",
                                                 "--upload-url",        "https://logs.example.org/ocpp",
                                                 "--uploads",           "custom-uploads",
                                                 "--no-sftp-uploads",
                                                 "--anonymous-uploads",
                                                 "--max-file-size",     "209715200",
                                                 "--max-total-size",    "1073741824",
                                                 "--retention-days",    "30",
                                                 "--evict-oldest");

            var applied = switches.Apply(new LogServerSettings());

            Assert.Multiple(() => {
                Assert.That(code,                             Is.Null, error);
                Assert.That(applied.HTTPPort.ToUInt16(),      Is.EqualTo(9443));
                Assert.That(applied.HTTPListen.ToString(),    Is.EqualTo("127.0.0.1"));
                Assert.That(applied.TLS?.Certificate?.IsStore, Is.True);
                Assert.That(applied.ClientCertificates,       Is.EqualTo(UploadClientCertificates.Require));
                Assert.That(applied.PublicURL?.ToString(),    Is.EqualTo("https://logs.example.org/ocpp/"));
                Assert.That(applied.Directory,                Is.EqualTo("custom-uploads"));
                Assert.That(applied.HTTP,                     Is.True);
                Assert.That(applied.SFTP,                     Is.False);
                Assert.That(applied.AnonymousHTTP,            Is.True);
                Assert.That(applied.MaxFileSize,              Is.EqualTo(209_715_200L));
                Assert.That(applied.MaxTotalSize,             Is.EqualTo(1_073_741_824L));
                Assert.That(applied.RetentionDays,            Is.EqualTo(30));
                Assert.That(applied.EvictOldest,              Is.True);
            });

        }

        [Test]
        public void InvalidSwitches_ExitTwo_AndExplainSpecificallyWhatIsWrong()
        {

            Assert.Multiple(() => {

                var unknown = Run("--upload-prot", "443");
                Assert.That(unknown.ExitCode, Is.EqualTo(2));
                Assert.That(unknown.Error,    Does.Contain("Unknown argument '--upload-prot'"));

                var badPort = Run("--upload-port", "0");
                Assert.That(badPort.ExitCode, Is.EqualTo(2));
                Assert.That(badPort.Error,    Does.Contain("--upload-port"));

                var badListen = Run("--upload-listen", "not-an-address");
                Assert.That(badListen.ExitCode, Is.EqualTo(2));
                Assert.That(badListen.Error,    Does.Contain("--upload-listen"));

                var urlWithCredentials = Run("--upload-url", "https://CS001:secret@logs.example.org/");
                Assert.That(urlWithCredentials.ExitCode, Is.EqualTo(2));
                Assert.That(urlWithCredentials.Error,    Does.Contain("credentials"), "the specific TryParsePublicURL error is preserved");

                var keyAlone = Run("--upload-https-key", "nonexistent.key");
                Assert.That(keyAlone.ExitCode, Is.EqualTo(2));

                var badMaxSize = Run("--max-total-size", "0");
                Assert.That(badMaxSize.ExitCode, Is.EqualTo(2));

                var badRetention = Run("--retention-days", "0");
                Assert.That(badRetention.ExitCode, Is.EqualTo(2));

                var conflictingMtls = Run("--upload-mtls", "--upload-mtls-optional");
                Assert.That(conflictingMtls.ExitCode, Is.EqualTo(2));

            });

        }

        [Test]
        public void SystemdUnitAndSocket_RefuseInvalidLogServerSwitches_BeforeWritingAnyUnit()
        {

            Assert.Multiple(() => {

                var typoInUnit = Run("--systemd-unit", "--upload-prot", "443");
                Assert.That(typoInUnit.ExitCode, Is.EqualTo(2));
                Assert.That(typoInUnit.Output,   Does.Not.Contain("[Service]"));

                var badPortInUnit = Run("--systemd-unit", "--upload-port", "abc");
                Assert.That(badPortInUnit.ExitCode, Is.EqualTo(2));
                Assert.That(badPortInUnit.Output,   Is.Empty);

                var badListenInSocket = Run("--systemd-socket", "--upload-listen", "999.999.999.999");
                Assert.That(badListenInSocket.ExitCode, Is.EqualTo(2));
                Assert.That(badListenInSocket.Output,   Is.Empty, "never falls back to listening on every address");

                var conflictingTlsInUnit = Run("--systemd-unit", "--upload-https", "--upload-https-cert", "/etc/logservercli/cert.pem");
                Assert.That(conflictingTlsInUnit.ExitCode, Is.EqualTo(2));
                Assert.That(conflictingTlsInUnit.Output,   Is.Empty);

                var keyWithoutCertInUnit = Run("--systemd-unit", "--upload-https-key", "/etc/logservercli/key.pem");
                Assert.That(keyWithoutCertInUnit.ExitCode, Is.EqualTo(2));
                Assert.That(keyWithoutCertInUnit.Output,   Is.Empty);

            });

        }

        [Test]
        public void SystemdUnitAndSocket_AcceptRemoteServerPaths_AndEmitCapabilitiesAndListeners()
        {

            var unit = Run("--systemd-unit",
                           "--upload-port",       "443",
                           "--uploads",           "/srv/logs",
                           "--upload-https-cert", "/var/lib/logservercli/tls/fullchain.pem",
                           "--upload-https-key",  "/var/lib/logservercli/tls/privkey.pem");

            var socket = Run("--systemd-socket",
                             "--upload-port",   "8443",
                             "--upload-listen", "192.0.2.10");

            var socketNoHttp = Run("--systemd-socket", "--no-http-uploads");

            Assert.Multiple(() => {
                Assert.That(unit.ExitCode,          Is.EqualTo(0), unit.Error);
                Assert.That(unit.Output,            Does.Contain("AmbientCapabilities=CAP_NET_BIND_SERVICE"));
                Assert.That(unit.Output,            Does.Contain("ReadWritePaths=/srv/logs"));
                Assert.That(unit.Output,            Does.Contain("Environment=HOME=%S/logservercli"));

                Assert.That(socket.ExitCode,        Is.EqualTo(0), socket.Error);
                Assert.That(socket.Output,          Does.Contain("ListenStream=192.0.2.10:8443"));
                Assert.That(socket.Output,          Does.Not.Contain("BindIPv6Only=both"));

                Assert.That(socketNoHttp.ExitCode,  Is.EqualTo(0), socketNoHttp.Error);
                Assert.That(socketNoHttp.Output,    Does.Not.Contain("8363"));
            });

        }

        [Test]
        public async Task DeploySystemdServiceFile_MatchesWhatSystemdUnitWrites()
        {

            var root         = NodeProgram.RepositoryRoot("LogServerCLI.slnx");
            var deployed     = File.ReadAllText(Path.Combine(root, "deploy", "logservercli.service")).Replace("\r\n", "\n");
            var entryDll     = Path.Combine(AppContext.BaseDirectory, "cloud.charging.open.LogServer.dll");

            Assert.That(File.Exists(entryDll), Is.True, $"Expected built entry assembly at '{entryDll}'.");

            var startInfo    = new ProcessStartInfo("dotnet", $"\"{entryDll}\" --systemd-unit") {
                                   RedirectStandardOutput  = true,
                                   RedirectStandardError   = true,
                                   UseShellExecute         = false
                               };

            using var proc   = Process.Start(startInfo)!;
            var generated    = (await proc.StandardOutput.ReadToEndAsync()).Replace("\r\n", "\n");
            var stderr       = await proc.StandardError.ReadToEndAsync();

            await proc.WaitForExitAsync();

            Assert.Multiple(() => {
                Assert.That(proc.ExitCode,  Is.EqualTo(0), stderr);
                Assert.That(generated,      Is.EqualTo(deployed),
                            "deploy/logservercli.service drifted from '--systemd-unit' output.");
            });

        }

    }

}
