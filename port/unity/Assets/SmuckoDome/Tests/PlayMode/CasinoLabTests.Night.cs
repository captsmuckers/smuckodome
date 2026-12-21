using System.Collections;
using System.Collections.Generic;
using SmuckoDome.App.Lobby;
using SmuckoDome.Core.Economy;
using SmuckoDome.Core.Gd;
using UnityEngine.TestTools;

namespace SmuckoDome.Tests.PlayMode
{
    /// <summary>The night board (casino.gd:702-757, casino_wallet's night payout): the rows the bank fills survive SMUCKO'S
    /// closing and the file; the 06:00 reset pays the finished night once (ChipsRules.NightPayout, golden casino_chips) and
    /// starts an empty one.</summary>
    public partial class CasinoLabTests
    {
        [UnityTest]
        public IEnumerator Night()
        {
            Casino.NightPersist = true;
            Casino.KeptNight = null;
            Casino.NightFile = "casino_night_unitylab.json";
            try
            {
                yield return Run("casino_night", 4, (lab, gs, y, me) =>
                {
                    var m = lab.M;
                    if (lab.At(0.3))
                    {
                        var c = y.Casino!;
                        var n = c.Night;
                        m["fresh"] = n.Rows.Count == 0;
                        n.Rows["k1"] = new NightRow { Name = "Ann", Stack = 900, Won = 400, Best = 300, Played = true };
                        n.Rows["k2"] = new NightRow { Name = "Bo", Stack = 500, Lost = 800, Played = true };
                        n.Rows["k3"] = new NightRow { Name = "Cy", Stack = 300, Drinks = 6, Played = true };
                        c.SaveNight();
                        var o = gs.Wallets.Files.ReadOrNull(Casino.NightFile) ?? "";
                        m["file_rows"] = o.Contains("\"k1\"") && o.Contains("\"k3\"");
                        y.Area.Shutdown();
                    }
                    else if (lab.At(0.8))
                    {
                        Casino.KeptNight = null;   // (a new server: the file's rows)
                        y.Area.Make();
                    }
                    else if (lab.At(1.3))
                    {
                        var c = y.Casino!;
                        m["rows_back"] = c.Night.Rows.Count == 3 && c.Night.Rows["k2"].Lost == 800;
                        var want = ChipsRules.NightPayout(c.Night);
                        var paid = c.CheckNight("2099-01-01");
                        m["paid"] = paid.Count;
                        bool same = paid.Count == want.Count;
                        for (int i = 0; same && i < paid.Count; i++)
                            same = paid[i] == want[i];
                        m["paid_as_core"] = same;
                        m["new_night"] = c.Night.Night == "2099-01-01" && c.Night.Rows.Count == 0;
                        m["once"] = c.CheckNight("2099-01-01").Count == 0;
                        lab.Ok = (bool)m["fresh"]! && (bool)m["file_rows"]! && (bool)m["rows_back"]! && (int)m["paid"]! >= 3 && (bool)m["paid_as_core"]! && (bool)m["new_night"]! && (bool)m["once"]!;
                        Casino.NightPersist = false;   // (nothing more to the lab file)
                        gs.Wallets.Files.Delete(Casino.NightFile);
                        lab.Done = true;
                    }
                }, "night payout: High Roller #1-3, DOWN BAD, THE HOUSE THANKS YOU; paid once", prebuilt: true);
            }
            finally
            {
                Casino.NightPersist = !UnityEngine.Application.isEditor;
                Casino.KeptNight = null;
                Casino.NightFile = "";
            }
        }
    }
}
