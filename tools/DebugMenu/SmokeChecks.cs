using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Sockets;
using System.Text.Json;
using System.Threading.Tasks;
using TamQuoc.Infrastructure;

namespace TamQuoc.DebugMenu
{
    internal static class SmokeChecks
    {
        private sealed class Session { public int port { get; set; } public string code { get; set; } }
        public static async Task<int> Run(string sessionPath, string reportPath)
        {
            var report = new List<string>();
            void Check(bool value, string name) { if (!value) throw new Exception(name); report.Add("PASS " + name); }
            try
            {
                Session session;
                int autoPid = 0;
                if (sessionPath == null)
                {
                    var found = DebugSessionDiscovery.FindRunningGames().FirstOrDefault() ?? throw new Exception("No running game was auto-discovered.");
                    session = new Session { port = found.Port, code = found.Code }; autoPid = found.ProcessId;
                }
                else session = JsonSerializer.Deserialize<Session>(File.ReadAllText(sessionPath), DebugClient.Json);
                using (var wrong = new DebugClient())
                {
                    bool refused = false;
                    try { await wrong.Connect(session.port, new string('0', 32)); } catch (InvalidOperationException) { refused = true; }
                    Check(refused, "Random session code required; wrong code refused");
                }
                using (var client = new DebugClient())
                {
                    if (sessionPath == null)
                    {
                        var automatic = await client.ConnectToRunningGame();
                        Check(automatic.ProcessId == autoPid, "Auto-discover and authenticate running game without any entered port or code");
                    }
                    else await client.Connect(session.port, session.code);
                    var reply = await client.Send(new DebugRequest { op = "status" });
                    Check(reply.ok, "Menu client authenticated to running Unity player");
                    reply = await client.Send(new DebugRequest { op = "catalog" });
                    Check(reply.ok && reply.catalog.Length == 177 && reply.catalog.Count(c => c.type == "Weapon") == 4, "Real loaded catalog includes 4 weapons");
                    reply = await client.Send(new DebugRequest { op = "round10", value = 421991 });
                    Check(reply.ok && reply.round == 10 && reply.phase == "Preparation" && reply.aiPaused && reply.reserve == 626 &&
                        reply.firstPlayer == 1 - new Random(421991 ^ 1374772973).Next(2) &&
                        reply.players.All(p => !p.ready && p.supply == 8 && p.shop.Length == 5 && p.hand.Length == 0 && p.board.Length == 0),
                        "Round 10 initializes preparation, 8 supply each, shops, full pool and alternating initiative together");
                    int first = reply.firstPlayer;
                    for (int p = 0; p < 2; p++)
                    {
                        reply = await client.Send(new DebugRequest { op = "supply", player = p, value = 20 });
                        Check(reply.ok && reply.players[p].supply == 20, "Set supply 20 for side " + p);
                        reply = await client.Send(new DebugRequest { op = "supply", player = p, value = 0 });
                        Check(reply.ok && reply.players[p].supply == 0, "Set supply 0 for side " + p);
                    }
                    reply = await client.Send(new DebugRequest { op = "supply", player = 0, value = 21 });
                    Check(!reply.ok && reply.players[0].supply == 0, "Out-of-range supply rejected without mutation");
                    await client.Send(new DebugRequest { op = "supply", player = 0, value = 20 });
                    // First replace specials with actual reserve units, preserving physical card totals.
                    for (int p = 0; p < 2; p++)
                    {
                        reply = await client.Send(new DebugRequest { op = "status" });
                        foreach (var special in reply.players[p].shop.Where(c => c.type != "Unit" && !string.IsNullOrEmpty(c.id)))
                        {
                            var cleared = await client.Send(new DebugRequest { op = "put_shop", player = p, slot = special.slot, cardId = p == 0 ? "U001" : "U002" });
                            Check(cleared.ok, "Replace existing special from shared reserve for side " + p);
                        }
                    }
                    reply = await client.Send(new DebugRequest { op = "catalog" });
                    int heroStock = reply.catalog.First(c => c.id == "H005").stock;
                    int reserve = reply.reserve;
                    reply = await client.Send(new DebugRequest { op = "put_shop", player = 0, slot = 0, cardId = "H005" });
                    Check(reply.ok && reply.reserve == reserve, "Replacing occupied offer returns old card to reserve");
                    reply = await client.Send(new DebugRequest { op = "catalog" });
                    Check(reply.catalog.First(c => c.id == "H005").stock == heroStock - 1, "Hero offer consumes one real shared-pool copy");
                    reply = await client.Send(new DebugRequest { op = "buy", player = 0, slot = 0 });
                    Check(reply.ok && reply.players[0].supply == 12 && reply.players[0].shop[0].id == "", "Buy hero through real rules, pay 8 and clear shop slot");
                    var hero = reply.players[0].hand.First(c => c.id == "H005");
                    reply = await client.Send(new DebugRequest { op = "deploy", player = 0, slot = 0, sourceId = hero.instanceId });
                    Check(reply.ok && reply.players[0].board.Any(c => c.id == "H005"), "Deploy hero through real formation rules");
                    reserve = reply.reserve;
                    reply = await client.Send(new DebugRequest { op = "put_shop", player = 0, slot = 0, cardId = "W001" });
                    Check(reply.ok && reply.reserve == reserve - 1, "Weapon into empty shop slot consumes shared-pool copy");
                    reply = await client.Send(new DebugRequest { op = "put_shop", player = 0, slot = 1, cardId = "W002" });
                    Check(!reply.ok && reply.players[0].shop[0].id == "W001", "Second special slot rejected atomically");
                    reply = await client.Send(new DebugRequest { op = "buy", player = 0, slot = 0 });
                    Check(reply.ok && reply.players[0].supply == 7, "Buy weapon through real rules, pay exactly 5");
                    var weapon = reply.players[0].hand.First(c => c.id == "W001");
                    reply = await client.Send(new DebugRequest { op = "equip", player = 0, sourceId = weapon.instanceId, targetId = "missing-unit" });
                    Check(!reply.ok && reply.players[0].hand.Any(c => c.id == "W001"), "Invalid equip retains weapon in hand");
                    reply = await client.Send(new DebugRequest { op = "equip", player = 0, sourceId = weapon.instanceId, targetId = hero.instanceId });
                    Check(reply.ok && reply.players[0].board.First(c => c.id == "H005").weaponId == "W001" && reply.players[0].supply == 7, "Equip correct hero using real command for free");
                    reply = await client.Send(new DebugRequest { op = "roll", player = 0 });
                    Check(reply.ok && reply.players[0].supply == 6 && reply.firstPlayer == first, "Roll costs 1 and preserves initiative");
                    await client.Send(new DebugRequest { op = "supply", player = 1, value = 20 });
                    reply = await client.Send(new DebugRequest { op = "put_shop", player = 1, slot = 0, cardId = "H077" });
                    Check(reply.ok, "AI shop can receive a hero");
                    reply = await client.Send(new DebugRequest { op = "buy", player = 1, slot = 0 });
                    Check(reply.ok, "AI buy uses same real rules");
                    var enemy = reply.players[1].hand.First(c => c.id == "H077");
                    reply = await client.Send(new DebugRequest { op = "deploy", player = 1, slot = 0, sourceId = enemy.instanceId });
                    Check(reply.ok, "AI deploy uses same real rules");
                    await client.Send(new DebugRequest { op = "ready", player = 0 });
                    await client.Send(new DebugRequest { op = "supply", player = 0, value = 20 });
                    reply = await client.Send(new DebugRequest { op = "roll", player = 0 });
                    Check(reply.ok && reply.phase == "Preparation" && reply.players[0].ready && reply.players[0].supply == 19, "Ready side can Roll without unlocking its formation");
                    var readyOffer = reply.players[0].shop.First(c => !string.IsNullOrEmpty(c.id));
                    reply = await client.Send(new DebugRequest { op = "buy", player = 0, slot = readyOffer.slot });
                    Check(reply.ok && reply.players[0].hand.Any(c => c.instanceId == readyOffer.instanceId && c.usableFromRound == 11), "Ready side can buy and hold a card for next round");
                    reply = await client.Send(new DebugRequest { op = "put_shop", player = 0, slot = 0, cardId = "W002" });
                    Check(!reply.ok && reply.players[0].ready, "Shop injection rejected after ready");
                    reply = await client.Send(new DebugRequest { op = "ready", player = 1 });
                    Check(reply.ok && reply.phase == "Combat", "Both ready starts real opening skills then combat");
                    await client.Send(new DebugRequest { op = "supply", player = 0, value = 20 });
                    reply = await client.Send(new DebugRequest { op = "roll", player = 0 });
                    Check(reply.ok && reply.phase == "Combat" && reply.players[0].supply == 19, "Combat Roll succeeds for one supply without changing phase");
                    var combatOffer = reply.players[0].shop.First(c => !string.IsNullOrEmpty(c.id));
                    reply = await client.Send(new DebugRequest { op = "buy", player = 0, slot = combatOffer.slot });
                    Check(reply.ok && reply.phase == "Combat" && reply.players[0].hand.Any(c => c.instanceId == combatOffer.instanceId && c.usableFromRound == 11), "Combat purchase goes to hand immediately for next round");
                    reply = await client.Send(new DebugRequest { op = "put_shop", player = 1, slot = 0, cardId = "W004" });
                    Check(!reply.ok, "Combat shop injection rejected for AI");
                    reply = await client.Send(new DebugRequest { op = "unsupported" });
                    Check(!reply.ok, "Unknown operation rejected");
                    reply = await client.Send(new DebugRequest { op = "round10", value = 309 });
                    Check(reply.ok && reply.firstPlayer == 0, "Player-first round initializes preparation for the player");
                    await client.Send(new DebugRequest { op = "pause_ai", value = 0 });
                    await Task.Delay(750);
                    reply = await client.Send(new DebugRequest { op = "status" });
                    Check(reply.phase == "Preparation" && !reply.players[1].ready && reply.players[1].supply == 8 && reply.players[1].board.Length == 0,
                        "AI waits during the player's first preparation");
                    reply = await client.Send(new DebugRequest { op = "round10", value = 42 });
                    Check(reply.ok && reply.firstPlayer == 1, "AI-first round initializes preparation for the AI");
                    await client.Send(new DebugRequest { op = "pause_ai", value = 0 });
                    for (int i = 0; i < 100; i++)
                    {
                        await Task.Delay(250);
                        reply = await client.Send(new DebugRequest { op = "status" });
                        if (reply.players[1].ready) break;
                    }
                    Check(reply.phase == "Preparation" && reply.round == 10 && reply.players[1].ready && !reply.players[0].ready && reply.players[0].supply == 8,
                        "Real game AI prepares and confirms ready before the player on an AI-first round");
                    await client.Send(new DebugRequest { op = "pause_ai", value = 1 });
                }
                // A separate test listener proves EOF is surfaced by the exact menu client.
                var listener = new System.Net.Sockets.TcpListener(System.Net.IPAddress.Loopback, 0); listener.Start();
                int closingPort = ((System.Net.IPEndPoint)listener.LocalEndpoint).Port;
                var peer = Task.Run(async () => { using (var socket = await listener.AcceptTcpClientAsync()) { using var stream = socket.GetStream(); using var rd = new StreamReader(stream); using var wr = new StreamWriter(stream) { AutoFlush = true }; await rd.ReadLineAsync(); await wr.WriteLineAsync("{\"ok\":true}"); } listener.Stop(); });
                using (var client = new DebugClient())
                {
                    await client.Connect(closingPort, new string('A', 32)); await peer;
                    bool lost = false; try { await client.Send(new DebugRequest { op = "status" }); } catch (IOException) { lost = true; } catch (SocketException) { lost = true; }
                    Check(lost && !client.Connected, "Menu client detects closed connection and clears connected state");
                }
                report.Add("RESULT " + report.Count + " checks passed against running Unity player + menu client.");
                File.WriteAllLines(reportPath, report); return 0;
            }
            catch (Exception ex) { report.Add("FAIL " + ex); File.WriteAllLines(reportPath, report); return 1; }
        }
    }
}
