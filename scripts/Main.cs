using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

public partial class Main : Node
{
	public static Main I; public static Save S; public static Net Net;
	public Hub Hub; public Raid Raid;
	public string LastResult = "", InsNote = "";

	public override void _Ready()
	{
		I = this; S = Save.Load();
		// 출격 중에 게임을 꺼 버렸다면 사망으로 정산한다(강제 종료로 장비를 지키는 꼼수 방지)
		if (S.InRaid) { S.InRaid = false; var lost = S.Insured ? new List<string>() : S.LoseEquipped(); S.Insured = false; LastResult = "귀환 실패: 출격 중 연결 종료\n가방의 전리품을 모두 잃었습니다.\n" + string.Join("\n", lost.Select(l => "잃은 장착 부품: " + l)); S.Write(); }
		Net = new Net { Name = "Net" }; AddChild(Net);
		ShowHub();
		var args = OS.GetCmdlineUserArgs();
		foreach (var a in args) if (a.StartsWith("--equip="))   // 시험용: --equip=자리:부품,자리:부품
			foreach (var kv in a.Substring(8).Split(',')) { var v = kv.Split(':'); S.Equip[int.Parse(v[0])] = new Stack { Item = 100 + int.Parse(v[1]) }; }
		foreach (var a in args) if (a.StartsWith("--map=")) MapPath = a.Substring(6);   // 시험용: --map=res://maps/맵.tscn
		if (args.Contains("--autoraid") || QuickStart) { QuickStart = false; Net.HostStartRaid(); }
		foreach (var a in args) if (a.StartsWith("--bot=")) { In.Bot = true; bot = a.Substring(6).Split(';'); }
	}

	// 자동 점검용: --bot="시간:명령;..." (k+W, k-W, b+L, yaw=1.2, pitch=.3, tp=x,y,z, shot=경로, god, quit)
	string[] bot; int botI; double botT;
	public override void _Process(double d)
	{
		if (bot == null) return; botT += d;
		while (botI < bot.Length)
		{
			var kv = bot[botI].Split(':', 2); if (double.Parse(kv[0]) > botT) break; botI++;
			var c = kv[1]; var me = Raid?.Me;
			if (c.StartsWith("k+")) In.Keys.Add(Enum.Parse<Key>(c.Substring(2)));
			else if (c.StartsWith("k-")) In.Keys.Remove(Enum.Parse<Key>(c.Substring(2)));
			else if (c.StartsWith("b+")) In.Btns.Add(c[2] == 'L' ? MouseButton.Left : MouseButton.Right);
			else if (c.StartsWith("b-")) In.Btns.Remove(c[2] == 'L' ? MouseButton.Left : MouseButton.Right);
			else if (c.StartsWith("yaw=") && me != null) me.Yaw = float.Parse(c.Substring(4));
			else if (c.StartsWith("pitch=") && me != null) me.Pitch = float.Parse(c.Substring(6));
			else if (c.StartsWith("tp=") && me != null) { var v = c.Substring(3).Split(','); me.GlobalPosition = new Vector3(float.Parse(v[0]), float.Parse(v[1]), float.Parse(v[2])); me.Velocity = Vector3.Zero; }
			else if (c.StartsWith("shot=")) GetViewport().GetTexture().GetImage().SavePng(c.Substring(5));
			else if (c == "tpcover" && me != null)
			{   // 가장 가까운 낮은 방벽 1.4m 앞에 서서 방벽을 바라본다
				var cv = City.Covers.OrderBy(x => x.P.DistanceTo(me.GlobalPosition)).First(); var n = new Basis(Vector3.Up, cv.Yaw) * Vector3.Back;
				me.GlobalPosition = cv.P + n * 1.4f + Vector3.Up * .2f; me.Velocity = Vector3.Zero; me.Yaw = Mathf.Atan2(n.X, n.Z); me.Pitch = 0;
			}
			else if (c == "cover" && me != null) GD.Print($"[bot] t={botT:0.0} cover={me.InCover} low={me.CoverLow} crouch={me.Crouched} edge={me.AtEdge} ahead={me.CoverAhead} aim={me.Aiming} pos={me.GlobalPosition} speed={me.Speed:0.0} ap={me.Ap:0}");
			else if (c.StartsWith("tpsee=") && me != null)
			{   // 해당 종류의 적이 눈높이로 보이는 14m 거리 지점으로 이동
				int ty = int.Parse(c.Substring(6)); bool ok = false;
				foreach (var e in Raid.Enemies.Values.Where(x => !x.Dead && x.Type == ty).OrderBy(x => x.Position.DistanceTo(me.GlobalPosition)))
				{
					for (int k = 0; k < 8 && !ok; k++)
					{
						var p = e.Position + new Vector3(Mathf.Cos(k * .785f), 0, Mathf.Sin(k * .785f)) * 14 + Vector3.Up * 1.2f;
						if (Raid.Blocked(e.Position + Vector3.Up * 1.7f, p) || Raid.Blocked(p, p + Vector3.Down * 1.1f) == false) continue;
						me.GlobalPosition = p - Vector3.Up * 1.1f; me.Velocity = Vector3.Zero; var dd = e.Position - p; me.Yaw = Mathf.Atan2(-dd.X, -dd.Z); me.Pitch = 0; ok = true;
					}
					if (ok) break;
				}
				GD.Print("[bot] tpsee " + ok);
			}
			else if (c == "god" && me != null) me.Ap = 1e7f;
			else if (c.StartsWith("time=") && Raid != null) Raid.Time = float.Parse(c.Substring(5));
			else if (c == "exits" && Raid != null) GD.Print("[bot] exits " + string.Join(" | ", Raid.Exits.Select(e => $"{e.Name} st={e.State} prog={e.Prog:0} wave={e.Wave}")) + $" threat={Raid.Threat} hunters={Raid.Enemies.Values.Count(e => !e.Dead && e.Hunter)}");
			else if (c == "info" && me != null) GD.Print($"[bot] t={botT:0.0} pos={me.GlobalPosition} speed={me.Speed:0.0} ap={me.Ap:0} en={me.En:0} target={(me.Target != null ? Enemy.Names[me.Target.Type] + " hp " + me.Target.Hp.ToString("0") : "-")} bag=[{string.Join(",", me.Bag.L.Select(x => Items.Name(x) + "x" + x.N))}] en={me.En:0}/{me.L.EnMax:0} inv={me.InvT > 0} zone={City.Zone(me.GlobalPosition)} done={me.Done} alive={Raid.Enemies.Values.Count(e => !e.Dead)}");
			else if (c.StartsWith("tpenemy=") && me != null)
			{
				int ty = int.Parse(c.Substring(8)); var e = Raid.Enemies.Values.Where(x => !x.Dead && x.Type == ty).OrderBy(x => x.Position.DistanceTo(me.GlobalPosition)).First();
				var p = e.Aim + new Vector3(0, ty <= 1 ? 0 : 1, 18); if (ty >= 4) p = e.Aim + new Vector3(0, 2, 30); me.GlobalPosition = p; me.Velocity = Vector3.Zero; me.Yaw = 0; me.Pitch = 0; 
			}
			else if (c.StartsWith("tpexit") && me != null) { me.GlobalPosition = Raid.Exits[c.Length > 6 ? int.Parse(c.Substring(6)) : 0].Pos + new Vector3(2, 1, 2); me.Velocity = Vector3.Zero; }
			else if (c.StartsWith("tpdbg=") && me != null) { var (dp, dd) = Raid.City.Dbg[int.Parse(c.Substring(6))]; me.GlobalPosition = dp; me.Velocity = Vector3.Zero; me.Yaw = Mathf.Atan2(-dd.X, -dd.Z); me.Pitch = 0; GD.Print($"[bot] dbg target {dp} dir {dd}"); }
			else if (c.StartsWith("exnow=")) { var ex = Raid.Exits[int.Parse(c.Substring(6))]; ex.State = 2; ex.OpenLeft = 25; }
			else if (c == "rivals" && Raid != null) GD.Print("[bot] rivals " + string.Join(" | ", Raid.Enemies.Values.Where(e => e.Type == 7).Select(e => $"{e.GlobalPosition} hp={e.Hp:0} dead={e.Dead} awake={e.Awake}")));
			else if (c == "net" && Raid != null) GD.Print($"[bot] net host={Net.IsHost} me={Multiplayer.GetUniqueId()} players={Net.Players.Count} avatars=[{string.Join(" ", Raid.Avatars.Select(a => a.Key + "@" + a.Value.GlobalPosition.ToString("0")))}] alive={Raid.Enemies.Values.Count(e => !e.Dead)} e0={Raid.Enemies.Values.OrderBy(e => e.Id).First().GlobalPosition.ToString("0")} exits={string.Join(",", Raid.Exits.Select(e => e.State))}");
			else if (c == "wpn" && me != null) GD.Print($"[bot] wpn t={botT:0.0} ap={me.Ap:0} shield={me.Shield:0} en={me.En:0} y={me.GlobalPosition.Y:0.0} L={me.Hands[0].W?.Name} mag={me.Hands[0].Mag} heat={me.Hands[0].Heat:0} chg={me.Hands[0].Charge:0.00} F={me.Hands[1].W?.Name} E={me.Shoulder(0)?.Name} Q={me.Shoulder(1)?.Name} exp={me.L.Expansion} left={me.PulseLeft} tgt={(me.Target != null ? me.Target.Hp.ToString("0") : "-")} near={Raid.Enemies.Values.Where(x => !x.Dead).OrderBy(x => x.Aim.DistanceTo(me.GlobalPosition)).First().Hp:0} alive={Raid.Enemies.Values.Count(e => !e.Dead)}");
			else if (c == "look" && me != null) { var e = Raid.Enemies.Values.Where(x => !x.Dead).OrderBy(x => x.Aim.DistanceTo(me.GlobalPosition)).First(); var lv = (e.Aim - me.Cam.GlobalPosition).Normalized(); me.Yaw = Mathf.Atan2(-lv.X, -lv.Z); me.Pitch = Mathf.Asin(lv.Y); GD.Print($"[bot] look {Enemy.Names[e.Type]} hp={e.Hp:0} d={e.Aim.DistanceTo(me.GlobalPosition):0}"); }
			else if (c == "tpclose" && me != null) { var e = Raid.Enemies.Values.Where(x => !x.Dead && x.Type == 4).OrderBy(x => x.Aim.DistanceTo(me.GlobalPosition)).First(); me.GlobalPosition = e.GlobalPosition + new Vector3(0, .3f, 4.5f); me.Velocity = Vector3.Zero; me.Yaw = 0; me.Pitch = 0; }
			else if (c == "exground" && Raid != null) foreach (var ex in Raid.Exits) { var (end, _, _, hit) = Raid.Scan(ex.Pos + Vector3.Up * 8, ex.Pos + Vector3.Down * 30, T.LWorld); GD.Print($"[bot] ex {ex.Name} pos={ex.Pos} ground={(hit ? end.Y : -999)}"); }
			else if (c == "tpcont" && me != null) { me.GlobalPosition = Raid.Conts.Values.Where(x => !x.Empty).OrderByDescending(x => x.Kind).First().Pos + new Vector3(0, .5f, 1); me.Velocity = Vector3.Zero; }
			else if (c == "hubpop") Hub?.BotPop();
			else if (c.StartsWith("orbit=")) Player.DbgOrbit = float.Parse(c.Substring(6));
			else if (c.StartsWith("hubpage=")) { var v = c.Substring(8).Split(','); Hub?.BotSet(int.Parse(v[0]), int.Parse(v[1])); }
			else if (c.StartsWith("give=")) { var v = c.Substring(5).Split(','); S.StashGrid.Add(new Stack { Item = int.Parse(v[0]), N = int.Parse(v[1]) }); Hub?.Refresh(); }
			else if (c == "host") Net.Host();
			else if (c.StartsWith("join=")) Net.Join(c.Substring(5));
			else if (c == "start") Net.HostStartRaid();
			else if (c == "lobby") GD.Print($"[bot] lobby {string.Join(",", Net.Players.Select(p => p.Key + "=" + p.Value))} status={Net.Status}");
			else if (c == "hub") ShowHub();
			else if (c == "quit") GetTree().Quit();
		}
	}

	public void ShowHub()
	{
		if (Raid != null) { Raid.QueueFree(); Raid = null; }
		Input.MouseMode = Input.MouseModeEnum.Visible;
		if (Hub == null) { Hub = new Hub { Name = "Hub" }; AddChild(Hub); }
		Hub.Refresh();
	}

	// 맵툴: 출격할 맵(빈 문자열 = 코드로 만드는 기본 도시). 맵 씬을 에디터에서 F6으로 실행하면 QuickStart로 곧장 그 맵에 출격한다
	public static string MapPath = ""; public static bool QuickStart;
	public static List<string> MapFiles()
	{
		var l = new List<string>(); var d = DirAccess.Open("res://maps"); if (d == null) return l;
		foreach (var f in d.GetFiles()) { var n = f.Replace(".remap", ""); if (n.EndsWith(".tscn") && !l.Contains("res://maps/" + n)) l.Add("res://maps/" + n); }
		l.Sort(); return l;
	}
	public void StartRaid(int seed)
	{
		if (Hub != null) { Hub.QueueFree(); Hub = null; }
		if (Raid != null) Raid.QueueFree();
		// 과적이면 무거운 비기본 부품부터 기본 부품으로 되돌린다(협동 참가자도 같은 규칙)
		for (int guard = 0; guard < Db.NS && Loadout.From(S.EquipDefs(), S.EquipLvs()).Overweight; guard++)
		{
			int hs = -1; for (int s = 0; s < Db.NS; s++) if (!S.IsBasic(s) && (hs < 0 || Items.Part(S.Equip[s].Item).Weight > Items.Part(S.Equip[hs].Item).Weight)) hs = s;
			if (hs < 0) break; var old = S.Equip[hs]; S.Equip[hs] = new Stack { Item = 100 + hs, Lv = S.BasicLv[hs] }; if (S.StashGrid.Add(old) > 0) S.Credits += Items.Val(old);
		}
		InsNote = ""; if (S.Insured) { int ic = S.InsCost(); if (S.Credits >= ic) { S.Credits -= ic; InsNote = $"출격 보험 적용: -{ic} 크레딧"; } else { S.Insured = false; InsNote = "크레딧 부족: 보험 미적용"; } }   // 보험료는 출격하는 순간의 장착으로 낸다
		S.Raids++; S.InRaid = true; S.Write();
		Raid = new Raid { Name = "Raid", Seed = seed }; AddChild(Raid);
	}

	// 호스트가 사라졌을 때: 내 잘못이 아니므로 장비는 지키고 가방만 잃는다
	public void Abort()
	{
		var me = Raid?.Me; if (me == null || me.Done) return;
		if (me.Downed) { me.Die("쓰러진 채 연결이 끊김"); return; }   // 쓰러진 뒤 선을 뽑아도 사망 정산
		foreach (var st in me.Safe.L) if (S.StashGrid.Add(st) > 0) S.Credits += Items.Val(st) * st.N;
		S.InRaid = false; S.Write(); LastResult = "긴급 귀환: 호스트와 연결이 끊겼습니다.\n장착 부품과 안전 주머니는 지켰고, 가방의 전리품은 잃었습니다.";
	}
	// 탈출/사망 정산
	public string Settle(bool extracted, Grid bag, Grid safe, string reason)
	{
		var sb = new System.Text.StringBuilder(); var stash = S.StashGrid;
		if (extracted)
		{
			S.Extracts++; int val = 0, sold = 0;
			sb.AppendLine("탈출 성공");
			foreach (var st in bag.L.Concat(safe.L).ToList())
			{
				val += Items.Val(st) * st.N;
				sb.AppendLine($"  {Items.Name(st)} x{st.N}");
				int left = stash.Add(st); if (left > 0) { sold += Items.Val(st) * left; S.Credits += Items.Val(st) * left; }
			}
			sb.AppendLine($"가져온 전리품 가치: {val} 크레딧 (창고에 보관됨)");
			if (sold > 0) sb.AppendLine($"창고가 가득 차서 일부를 자동 판매: +{sold}");
		}
		else
		{
			sb.AppendLine("귀환 실패: " + reason);
			sb.AppendLine("가방의 전리품을 모두 잃었습니다.");
			foreach (var st in safe.L) { int left = stash.Add(st.Clone()); if (left > 0) S.Credits += Items.Val(st) * left; sb.AppendLine($"안전 주머니: {Items.Name(st)} x{st.N} 은(는) 지켰습니다."); }
			safe.L.Clear();
			if (S.Insured) sb.AppendLine("보험 적용: 장착 부품을 회수했습니다.");
			else foreach (var l in S.LoseEquipped()) sb.AppendLine("잃은 장착 부품: " + l);
			sb.AppendLine($"안전 소켓({Db.SlotNames[S.SafeSlot]})과 기본 부품은 남았습니다.");
		}
		S.InRaid = false; S.Insured = false; S.Write();
		return LastResult = sb.ToString();
	}
}
