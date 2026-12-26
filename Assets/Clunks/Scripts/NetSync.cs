using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Clunks
{
    /// <summary>Eingaben eines Frames (Tastatur, Maus oder Touch).</summary>
    public struct PlayerInput
    {
        public int Move, AimDir;
        public bool Fire, Jump;
        public bool HasAbs;
        public float AbsAim;
        public sbyte AbsFacing;
        public bool HasTarget;
        public Vector2 Target;
    }

    /// <summary>Steuerpaket eines Mitspielers. Jedes Paket enthält den kompletten Stand – geht eins verloren, macht das nichts.</summary>
    public struct ControlMsg
    {
        public ushort Seq;
        public sbyte Move, Facing;
        public bool Fire, HasAim, HasTarget;
        public float Aim, Charge;
        public byte Jumps;       // laufende Nummer der Sprünge
        public Vector2 Target;

        public void Write(BinaryWriter w)
        {
            w.Write(Seq);
            int f = (Move + 1) | (Fire ? 4 : 0) | (HasAim ? 8 : 0) | (HasTarget ? 16 : 0) | (Facing >= 0 ? 32 : 0);
            w.Write((byte)f);
            w.Write((short)Mathf.RoundToInt(Mathf.Clamp(Aim, -180f, 180f) * 100f));
            w.Write((byte)Mathf.RoundToInt(Mathf.Clamp01(Charge) * 255f));
            w.Write(Jumps);
            if (HasTarget) w.WriteV2(Target);
        }

        public static ControlMsg Read(BinaryReader r)
        {
            var c = new ControlMsg { Seq = r.ReadUInt16() };
            int f = r.ReadByte();
            c.Move = (sbyte)Mathf.Clamp((f & 3) - 1, -1, 1);
            c.Fire = (f & 4) != 0;
            c.HasAim = (f & 8) != 0;
            c.HasTarget = (f & 16) != 0;
            c.Facing = (f & 32) != 0 ? (sbyte)1 : (sbyte)-1;
            c.Aim = r.ReadInt16() / 100f;
            c.Charge = r.ReadByte() / 255f;
            c.Jumps = r.ReadByte();
            if (c.HasTarget) c.Target = r.ReadV2();
            return c;
        }
    }

    /// <summary>
    /// Läuft nur bei Mitspielern (nicht auf dem Host) und macht schwankendes Internet erträglich:
    /// 1. Pakete, die ungleichmäßig ankommen, werden gleichmäßig abgespielt (kleiner, selbst angepasster Puffer).
    /// 2. Die eigene Figur wird sofort vorausberechnet statt auf die Antwort des Hosts zu warten;
    ///    kommt der echte Stand, wird sanft korrigiert.
    /// 3. Zielen und Aufladen passieren lokal. Beim Loslassen wird die exakte Schussstärke geschickt.
    /// </summary>
    public class NetSync
    {
        const float Step = 1f / Defs.SimHz;
        public const float MaxBuffer = 0.12f;

        readonly Action<byte[], bool> send;   // Daten, schnell (unzuverlässig)

        public NetSync(Action<byte[], bool> send) { this.send = send; }

        // ---------------- Empfangspuffer ----------------

        struct Item { public float Due; public byte[] Data; }
        readonly List<Item> queue = new List<Item>();
        float lastDue, minCur = float.MaxValue, minPrev = float.MaxValue, bucketAt = -100f;
        float lateAvg, lateVar;
        bool gotSnap;
        ushort lastSeq;
        float lastAckAt = -1f;
        bool ackPending;
        public float LastSnapAt { get; private set; }

        /// <summary>Aktuelle Puffer-Verzögerung in Sekunden (passt sich an die Schwankung an).</summary>
        public float Buffer => Mathf.Clamp(lateAvg + 2f * lateVar, 0f, MaxBuffer);

        public void Enqueue(byte[] data, float now)
        {
            float due;
            if (data.Length > 7 && data[0] == (byte)MsgType.Snapshot)
            {
                ushort seq = BitConverter.ToUInt16(data, 1);
                if (gotSnap && (short)(seq - lastSeq) <= 0) return;   // veraltet oder doppelt
                gotSnap = true;
                lastSeq = seq;
                ackPending = true;
                float diff = now - BitConverter.ToSingle(data, 3);
                if (now - bucketAt > 4f) { minPrev = bucketAt < 0f ? diff : minCur; minCur = diff; bucketAt = now; }
                if (diff < minCur) minCur = diff;
                float late = diff - Mathf.Min(minCur, minPrev);
                float capped = Mathf.Min(late, 0.3f);
                lateVar += (Mathf.Abs(capped - lateAvg) - lateVar) / 16f;
                lateAvg += (capped - lateAvg) / 16f;
                due = Mathf.Max(now, now - late + Buffer);
            }
            else due = queue.Count > 0 ? lastDue : now;   // Ereignisse in der Reihenfolge der Zustände
            if (due < lastDue && queue.Count > 0) due = lastDue;
            lastDue = due;
            queue.Add(new Item { Due = due, Data = data });
        }

        /// <summary>Fällige Pakete anwenden und den Empfang bestätigen (daran drosselt der Host die Sendemenge).</summary>
        public void Pump(float now, Action<byte[]> apply, bool all = false)
        {
            int n = 0;
            while (n < queue.Count && (all || queue[n].Due <= now + 0.001f)) n++;
            if (n > 0)
            {
                var part = queue.GetRange(0, n);
                queue.RemoveRange(0, n);
                foreach (var it in part)
                {
                    if (it.Data[0] == (byte)MsgType.Snapshot) LastSnapAt = now;
                    apply(it.Data);
                }
            }
            if (ackPending && now - lastAckAt >= 0.045f)
            {
                ackPending = false;
                lastAckAt = now;
                ushort s = lastSeq;
                send(MsgIO.Build(MsgType.SnapAck, w => w.Write(s)), true);
            }
        }

        public void Clear() { queue.Clear(); pred = null; hist.Clear(); }

        // ---------------- Eigene Figur vorausberechnen ----------------

        struct Rec
        {
            public float T;
            public sbyte Move, Facing;
            public bool Jump, Jet, Thrust, Face;
        }

        readonly List<Rec> hist = new List<Rec>();
        readonly float[] sentAt = new float[65536 / 64];
        BotState pred;
        bool canFlip;
        float lastJump = -10f;
        Vector2 visOff;
        float acc;
        bool jumpQueued;

        ushort seqOut;
        byte jumps;
        float aim;
        sbyte facing = 1;
        int aimTurn = -1, aimBot = -1;
        bool fireWas, charging;
        float charge, fireLatchUntil;
        ControlMsg lastSent;
        float lastSentAt = -10f;
        int resend;
        int pendWeapon = -1;
        float pendWeaponUntil;

        /// <summary>Vorhersage-Korrektur der letzten Antwort in px (für Tests/Diagnose).</summary>
        public float LastError { get; private set; }
        public bool Predicting => pred != null;

        static bool Guided(WorldState w)
        {
            foreach (var p in w.Projs)
                if (!p.Frag && Defs.IsCustom((int)p.Kind) && Defs.Custom((int)p.Kind).behavior == "Rakete") return true;
            return false;
        }

        static bool CanPredict(WorldState w, bool my)
        {
            var a = w.Active;
            return my && a != null && a.Alive && !a.Sunk && w.Countdown <= 0f
                   && (w.Phase == Phase.Turn || w.Phase == Phase.Retreat)
                   && w.TorchTime <= 0f && !w.ReelActive && !Guided(w);
        }

        /// <summary>Gewählte Waffe sofort anzeigen, bis der Host sie bestätigt.</summary>
        public void SelectWeapon(WorldState w, int weapon, float now)
        {
            if (w.Phase != Phase.Turn || w.HasFired || charging || w.JetActive || w.TorchTime > 0f || w.ReelActive) return;
            if (!Defs.HasAmmo(w.ActiveTeam, weapon)) return;
            pendWeapon = weapon;
            pendWeaponUntil = now + 1.5f;
            w.Weapon = (WeaponId)weapon;
        }

        /// <summary>Direkt nach dem Einlesen eines Zustandspakets: vom echten Stand aus neu vorausrechnen.</summary>
        public void OnSnapshot(WorldState w, ScrapTerrain t, bool my, bool hasAck, ushort ack, float age)
        {
            // Host hat die Waffenwahl bestätigt? Sonst weiter die eigene Wahl zeigen
            if (pendWeapon >= 0)
            {
                if ((int)w.Weapon == pendWeapon) pendWeapon = -1;
                else if (my && w.Phase == Phase.Turn && !w.HasFired) w.Weapon = (WeaponId)pendWeapon;
            }
            if (!CanPredict(w, my) || !hasAck || pred == null || pred.Id != w.ActiveBot) { pred = null; return; }
            var gear = w.ActiveTeam.Gear;
            float t0 = sentAt[ack % sentAt.Length] + age;
            Vector2 shown = pred.Pos + visOff;
            var b = Copy(w.Active);
            canFlip = w.CanFlip;
            lastJump = t0 - w.SinceJump;
            int drop = 0;
            while (drop < hist.Count && hist[drop].T <= t0 + Step * 0.5f) drop++;
            hist.RemoveRange(0, drop);
            foreach (var h in hist) Apply(t, b, gear, h);
            LastError = (b.Pos - pred.Pos).magnitude;
            pred = b;
            visOff = shown - b.Pos;
            if (visOff.sqrMagnitude > 90f * 90f) visOff = Vector2.zero;
        }

        static BotState Copy(BotState s) => new BotState
        {
            Id = s.Id, Team = s.Team, Pos = s.Pos, Vel = s.Vel, Grounded = s.Grounded,
            Facing = s.Facing, Aim = s.Aim, ChuteOpen = s.ChuteOpen
        };

        void Apply(ScrapTerrain t, BotState b, GearId gear, Rec h)
        {
            if (h.Face) b.Facing = h.Facing;
            if (h.Jump && !h.Jet) BotPhysics.Jump(b, gear, h.T, ref canFlip, ref lastJump);
            if (h.Jet) BotPhysics.Jet(b, Step, h.Thrust, h.Move);
            if (b.Grounded) b.ChuteOpen = false;
            BotPhysics.Unstick(t, b);
            BotPhysics.Step(t, b, gear, Step, h.Move);
        }

        /// <summary>Einmal pro Frame: Eingaben verarbeiten, senden und die eigene Figur bewegen.</summary>
        public void Frame(WorldState w, ScrapTerrain t, float now, float dt, bool my, bool act, PlayerInput inp)
        {
            var a = w.Active;
            w.PredictedBot = -1;
            if (!my || a == null)
            {
                pred = null; hist.Clear(); charging = false; charge = 0f; fireWas = inp.Fire; aimTurn = -1; pendWeapon = -1; acc = 0f;
                jumpQueued = false;
                return;
            }

            // gewählte Waffe bis zur Bestätigung halten
            if (pendWeapon >= 0)
            {
                if (now > pendWeaponUntil || w.HasFired || w.Phase != Phase.Turn) pendWeapon = -1;
                else w.Weapon = (WeaponId)pendWeapon;
            }

            // Zielen passiert komplett lokal
            if (aimTurn != w.TurnNumber || aimBot != w.ActiveBot)
            {
                aimTurn = w.TurnNumber; aimBot = w.ActiveBot;
                aim = a.Aim; facing = a.Facing;
                charging = false; charge = 0f; fireLatchUntil = 0f;
                pred = null; hist.Clear(); visOff = Vector2.zero;
            }
            bool aiming = act && w.Phase == Phase.Turn && !w.HasFired;
            if (aiming)
            {
                if (inp.HasAbs) { aim = Mathf.Clamp(inp.AbsAim, Defs.AimMin, Defs.AimMax); facing = inp.AbsFacing; }
                aim = Mathf.Clamp(aim + inp.AimDir * Defs.AimSpeed * dt, Defs.AimMin, Defs.AimMax);
            }

            // Feuern: Aufladen lokal, abgeschickt wird die exakte Stärke
            bool canShoot = aiming && !w.JetActive && w.TorchTime <= 0f && !w.ReelActive && Defs.IsWeapon(w.Weapon)
                            && Defs.HasAmmo(w.ActiveTeam, (int)w.Weapon) && now >= fireLatchUntil;
            bool press = inp.Fire && !fireWas;
            fireWas = inp.Fire;
            float shoot = -1f;
            if (!canShoot) { charging = false; charge = 0f; }
            else if (Defs.Def((int)w.Weapon).Charged)
            {
                if (press && !charging) { charging = true; charge = 0f; }
                if (charging)
                {
                    charge += dt / Defs.ChargeTime;
                    if (charge >= 1f || !inp.Fire) shoot = Mathf.Clamp(charge, 0.08f, 1f);
                }
            }
            else if (press) shoot = 1f;

            int move = act && !charging ? inp.Move : 0;
            if (move != 0) facing = (sbyte)move;
            if (act && inp.Jump && !charging) { jumps++; jumpQueued = true; }

            var msg = new ControlMsg
            {
                Move = (sbyte)move, Facing = facing, Fire = act && inp.Fire, HasAim = aiming, Aim = aim,
                Charge = charging ? Mathf.Max(0.01f, charge) : 0f, Jumps = jumps,
                HasTarget = inp.HasTarget, Target = inp.Target
            };
            if (shoot >= 0f)
            {
                byte wid = (byte)w.Weapon;
                float pw = shoot;
                Stamp(ref msg, now);
                msg.Charge = 0f;
                var m = msg;
                send(MsgIO.Build(MsgType.CmdFire, wr => { m.Write(wr); wr.Write(wid); wr.Write(pw); }), false);
                if (Defs.Def(wid).Charged) fireLatchUntil = now + 0.6f;   // Antwort abwarten, nicht gleich neu aufladen
                charging = false; charge = 0f;
                lastSent = msg; lastSentAt = now;
            }
            else SendControl(ref msg, now);

            w.Charging = charging;
            w.Charge = charge;

            // Vorausrechnen
            if (CanPredict(w, my))
            {
                if (pred == null) { pred = Copy(a); visOff = Vector2.zero; hist.Clear(); acc = 0f; canFlip = w.CanFlip; }
                acc += Mathf.Min(dt, 0.1f);
                float at = now;
                while (acc >= Step)
                {
                    acc -= Step;
                    at += Step;
                    var h = new Rec
                    {
                        T = at, Move = (sbyte)move, Facing = facing, Face = aiming, Jump = jumpQueued,
                        Jet = w.JetActive, Thrust = inp.Fire && act
                    };
                    jumpQueued = false;
                    hist.Add(h);
                    if (hist.Count > 180) hist.RemoveAt(0);
                    Apply(t, pred, w.ActiveTeam.Gear, h);
                }
                visOff *= Mathf.Exp(-dt * 12f);
                a.Pos = pred.Pos + visOff;
                a.Vel = pred.Vel;
                a.Grounded = pred.Grounded;
                a.Facing = pred.Facing;
                w.PredictedBot = a.Id;
            }
            else { pred = null; jumpQueued = false; }
            if (aiming) { a.Aim = aim; a.Facing = facing; }
        }

        void Stamp(ref ControlMsg m, float now)
        {
            m.Seq = ++seqOut;
            sentAt[m.Seq % sentAt.Length] = now;
        }

        void SendControl(ref ControlMsg m, float now)
        {
            var l = lastSent;
            bool edge = m.Move != l.Move || m.Fire != l.Fire || m.Jumps != l.Jumps || m.HasTarget != l.HasTarget || (m.Charge > 0f) != (l.Charge > 0f);
            bool soft = m.Aim != l.Aim || m.Facing != l.Facing || m.Charge != l.Charge || (m.HasTarget && m.Target != l.Target);
            if (edge) resend = 2;   // wichtige Wechsel noch zweimal schicken, falls ein Paket verloren geht
            float wait = edge ? 0f : soft || resend > 0 ? 0.033f : 0.1f;
            if (now - lastSentAt < wait) return;
            if (!edge && resend > 0) resend--;
            Stamp(ref m, now);
            var c = m;
            send(MsgIO.Build(MsgType.Control, wr => c.Write(wr)), true);
            lastSent = m;
            lastSentAt = now;
        }
    }
}
