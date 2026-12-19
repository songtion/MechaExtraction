using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

// 협동 네트워크: 호스트가 적·전리품·탈출을 판정하고, 각자 자기 캐릭터를 판정한다.
public partial class Net : Node
{
    public Dictionary<int, string> Players = new();
    public string Status = "솔로";
    const MultiplayerApi.RpcMode Any = MultiplayerApi.RpcMode.AnyPeer, Auth = MultiplayerApi.RpcMode.Authority;
    const MultiplayerPeer.TransferModeEnum Rel = MultiplayerPeer.TransferModeEnum.Reliable, Unrel = MultiplayerPeer.TransferModeEnum.Unreliable, UnrelOrd = MultiplayerPeer.TransferModeEnum.UnreliableOrdered;

    public int MyId => Multiplayer.GetUniqueId();
    public bool IsHost => Multiplayer.IsServer();
    public bool Online => Multiplayer.MultiplayerPeer is ENetMultiplayerPeer;
    int Sender() { int s = Multiplayer.GetRemoteSenderId(); return s == 0 ? MyId : s; }
    Raid R => Main.I.Raid;

    public override void _Ready()
    {
        Players[1] = Main.S.Name;
        Multiplayer.PeerDisconnected += id =>
        {
            Players.Remove((int)id);
            if (IsHost) SyncLobbyAll();
            R?.PeerLeft((int)id);
            Main.I.Hub?.Refresh();
        };
        Multiplayer.ConnectedToServer += () => { Status = "참가 완료"; RpcId(1, MethodName.Register, Main.S.Name); Main.I.Hub?.Refresh(); };
        Multiplayer.ConnectionFailed += () => { GoOffline("접속 실패"); };
        Multiplayer.ServerDisconnected += () => { bool inRaid = R != null; GoOffline("호스트와 연결이 끊김"); if (inRaid) { Main.I.Abort(); Main.I.ShowHub(); } };
    }

    public void GoOffline(string status = "솔로")
    {
        Multiplayer.MultiplayerPeer = new OfflineMultiplayerPeer();
        Players.Clear(); Players[1] = Main.S.Name; Status = status; Main.I.Hub?.Refresh();
    }
    public void Host()
    {
        var p = new ENetMultiplayerPeer();
        var e = p.CreateServer(T.Port, 3);
        if (e != Error.Ok) { Status = "방 만들기 실패: " + e; return; }
        Multiplayer.MultiplayerPeer = p; Players.Clear(); Players[1] = Main.S.Name;
        Status = $"방 열림 (포트 {T.Port}). 친구에게 내 IP를 알려 주세요.";
    }
    public void Join(string ip)
    {
        var p = new ENetMultiplayerPeer();
        var e = p.CreateClient(ip.Trim(), T.Port);
        if (e != Error.Ok) { Status = "참가 실패: " + e; return; }
        Multiplayer.MultiplayerPeer = p; Players.Clear(); Status = "접속 중...";
    }

    [Rpc(Any, TransferMode = Rel)] void Register(string name) { if (!IsHost) return; Players[Sender()] = name; SyncLobbyAll(); }
    void SyncLobbyAll() { Rpc(MethodName.SyncLobby, Players.Keys.ToArray(), Players.Values.ToArray()); Main.I.Hub?.Refresh(); }
    [Rpc(Auth, TransferMode = Rel)] void SyncLobby(int[] ids, string[] names)
    { Players.Clear(); for (int i = 0; i < ids.Length; i++) Players[ids[i]] = names[i]; Main.I.Hub?.Refresh(); }

    public void HostStartRaid() { if (IsHost) Rpc(MethodName.StartRaid, (int)(GD.Randi() % 100000), Main.MapPath); }
    [Rpc(Auth, CallLocal = true, TransferMode = Rel)] void StartRaid(int seed, string map) { Main.MapPath = map; Main.I.StartRaid(seed); }   // map: 맵툴로 만든 맵의 경로(빈 문자열이면 기본 도시)

    // ----- 플레이어 -----
    public void SendLoadout(int[] defs) => Rpc(MethodName.LoadoutRpc, defs);
    [Rpc(Any, TransferMode = Rel)] void LoadoutRpc(int[] defs) => R?.SetAvatarLoadout(Sender(), defs);
    public void SendState(Vector3 p, float yaw, int flags) => Rpc(MethodName.PState, p, yaw, flags);
    [Rpc(Any, TransferMode = UnrelOrd)] void PState(Vector3 p, float yaw, int flags) => R?.AvatarState(Sender(), p, yaw, flags);
    public void SendFx(int kind, Vector3 a, Vector3 b) => Rpc(MethodName.FxRpc, kind, a, b);
    [Rpc(Any, TransferMode = Unrel)] void FxRpc(int kind, Vector3 a, Vector3 b) => R?.RemoteFx(kind, a, b);
    public void SendDone(int status) => Rpc(MethodName.DoneRpc, status);
    [Rpc(Any, CallLocal = true, TransferMode = Rel)] void DoneRpc(int status) => R?.PeerDone(Sender(), status);
    public void SendRevive(int peer) => RpcId(peer, MethodName.ReviveRpc);
    [Rpc(Any, TransferMode = Rel)] void ReviveRpc() => R?.Me?.Revive();

    // ----- 적 -----
    public void HitEnemy(int id, int part, float dmg, float imp, float direct)
    { if (IsHost) R?.HostHitEnemy(id, part, dmg, imp, direct, MyId); else RpcId(1, MethodName.HitEnemyRpc, id, part, dmg, imp, direct); }
    [Rpc(Any, TransferMode = Rel)] void HitEnemyRpc(int id, int part, float dmg, float imp, float direct) { if (IsHost) R?.HostHitEnemy(id, part, dmg, imp, direct, Sender()); }
    public void SendSnap(byte[] data) => Rpc(MethodName.SnapRpc, data);
    [Rpc(Auth, TransferMode = UnrelOrd)] void SnapRpc(byte[] data) => R?.ApplySnap(data);
    public void SendEnemySpawn(int id, int type, Vector3 p) => Rpc(MethodName.EnemySpawnRpc, id, type, p);
    [Rpc(Auth, CallLocal = true, TransferMode = Rel)] void EnemySpawnRpc(int id, int type, Vector3 p) => R?.SpawnEnemy(id, type, p);
    public void SendEnemyEvent(int id, int ev, int arg) => Rpc(MethodName.EnemyEventRpc, id, ev, arg);
    [Rpc(Auth, CallLocal = true, TransferMode = Rel)] void EnemyEventRpc(int id, int ev, int arg) => R?.EnemyEvent(id, ev, arg);
    public void SendEnemyFire(int id, int kind, Vector3 o, Vector3 dir, int target) => Rpc(MethodName.EnemyFireRpc, id, kind, o, dir, target);
    [Rpc(Auth, CallLocal = true, TransferMode = Rel)] void EnemyFireRpc(int id, int kind, Vector3 o, Vector3 dir, int target) => R?.EnemyFire(id, kind, o, dir, target);
    public void SendMelee(int target, float dmg, Vector3 at) => Rpc(MethodName.MeleeRpc, target, dmg, at);
    [Rpc(Auth, CallLocal = true, TransferMode = Rel)] void MeleeRpc(int target, float dmg, Vector3 at) => R?.EnemyMelee(target, dmg, at);

    // ----- 전리품·탈출 -----
    public void SendCont(int id, int kind, Vector3 p, int[] items, int[] ns) => Rpc(MethodName.ContRpc, id, kind, p, items, ns);
    [Rpc(Auth, CallLocal = true, TransferMode = Rel)] void ContRpc(int id, int kind, Vector3 p, int[] items, int[] ns) => R?.ContSpawn(id, kind, p, items, ns);
    public void ReqTake(int cid, int slot) { if (IsHost) R?.HostTake(cid, slot, MyId); else RpcId(1, MethodName.ReqTakeRpc, cid, slot); }
    [Rpc(Any, TransferMode = Rel)] void ReqTakeRpc(int cid, int slot) { if (IsHost) R?.HostTake(cid, slot, Sender()); }
    public void SendTaken(int cid, int slot, int peer) => Rpc(MethodName.TakenRpc, cid, slot, peer);
    [Rpc(Auth, CallLocal = true, TransferMode = Rel)] void TakenRpc(int cid, int slot, int peer) => R?.Taken(cid, slot, peer);
    public void ReqCall(int idx) { if (IsHost) R?.HostCall(idx, MyId); else RpcId(1, MethodName.ReqCallRpc, idx); }
    [Rpc(Any, TransferMode = Rel)] void ReqCallRpc(int idx) { if (IsHost) R?.HostCall(idx, Sender()); }
    public void SendEx(int idx, int st, float prog, float open, float readyIn) => Rpc(MethodName.ExRpc, idx, st, prog, open, readyIn);
    [Rpc(Auth, CallLocal = true, TransferMode = Rel)] void ExRpc(int idx, int st, float prog, float open, float readyIn) => R?.ExSync(idx, st, prog, open, readyIn);
    public void ReqDrop(Vector3 p, int[] items, int[] ns) { if (items.Length == 0) return; if (IsHost) R?.HostDrop(p, items, ns); else RpcId(1, MethodName.ReqDropRpc, p, items, ns); }
    [Rpc(Any, TransferMode = Rel)] void ReqDropRpc(Vector3 p, int[] items, int[] ns) { if (IsHost && items.Length == ns.Length) R?.HostDrop(p, items, ns); }
    public void Noise(Vector3 p, float r) { if (IsHost) R?.HostAlert(p, r); else RpcId(1, MethodName.NoiseRpc, p, r); }
    [Rpc(Any, TransferMode = Unrel)] void NoiseRpc(Vector3 p, float r) { if (IsHost) R?.HostAlert(p, Mathf.Min(r, 120)); }
    public void SendMsg(string s, bool warn) => Rpc(MethodName.MsgRpc, s, warn);
    [Rpc(Auth, CallLocal = true, TransferMode = Rel)] void MsgRpc(string s, bool warn) { if (R == null) return; if (warn) R.Hud.Warn(s); R.Hud.Msg(s); }
    public void SendPing(Vector3 p) => Rpc(MethodName.PingRpc, p);
    [Rpc(Any, CallLocal = true, TransferMode = Rel)] void PingRpc(Vector3 p) => R?.SetPing(p, Sender());
}
