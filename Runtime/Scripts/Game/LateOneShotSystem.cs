using System.Collections.Generic;

namespace LOP
{
    /// <summary>
    /// 늦게 온 한 번만 누르는 입력(날갯짓·대시)을 서버가 살릴지 정한다. 스펙 2026-12-14-flappy-late-flap §4.
    ///
    /// <para>서버는 입력을 제 틱에만 쓰고 지나서 온 것은 버린다. 이동처럼 계속 누르는 입력은 직전 값으로 메워져
    /// 티가 안 나지만, 날갯짓은 통째로 사라진다. 그래서 허용 틱 수 안에서 늦게 온 것은 <b>도착 뒤 첫 틱</b>에
    /// 적용한다(거슬러 적용하지 않는다 — 이미 알린 결과가 뒤집히고, 틱을 과거로 적어 이득을 볼 수 있다).
    /// 같은 방식: Unity NetCode for Entities(늦은 커맨드를 현재 틱으로), Teeworlds 서버, Source·Unreal의 만료 상한.</para>
    ///
    /// <para>모드가 <see cref="InputBuffer.LateOneShotWindow"/>를 켜야 동작한다. 기본 0이면 아무것도 바꾸지 않는다.</para>
    /// </summary>
    public class LateOneShotSystem
    {
        /// <summary>이력 비트 칸 수 = 기억하는 앞뒤 범위(틱).</summary>
        public const int HistoryTicks = 32;

        private readonly List<long> scratch = new List<long>();

        /// <summary>
        /// 받은 커맨드 하나에 실린 날갯짓·대시를 기억한다. 버퍼의 번호 거르기보다 <b>먼저</b> 불러야 한다 —
        /// 더 새 커맨드를 이미 처리했으면 옛 번호 커맨드는 버퍼가 즉시 거부해서, 그 안의 날갯짓이 사라진다.
        /// </summary>
        public void Note(InputBuffer buffer, long tick, bool jump, bool dash, long serverTick)
        {
            if (buffer.LateOneShotWindow <= 0)
            {
                return;
            }
            if (jump) NoteOne(buffer.Flaps, tick, serverTick);
            if (dash) NoteOne(buffer.Dashes, tick, serverTick);
        }

        /// <summary>패킷의 이력 비트(비트 i = packetTick - i 틱에 눌렀다)를 기억한다.</summary>
        public void NoteHistory(InputBuffer buffer, long packetTick, uint jumpBits, uint dashBits, long serverTick)
        {
            if (buffer.LateOneShotWindow <= 0)
            {
                return;
            }
            for (int i = 0; i < HistoryTicks; i++)
            {
                uint bit = 1u << i;
                if ((jumpBits & bit) != 0) NoteOne(buffer.Flaps, packetTick - i, serverTick);
                if ((dashBits & bit) != 0) NoteOne(buffer.Dashes, packetTick - i, serverTick);
            }
        }

        /// <summary>
        /// 클라 되감기용(spec 2026-12-14 §9). 앵커 틱 기준으로 내가 누른 것(<paramref name="jumpPressed"/>) 중 서버가 결론 안 낸 것
        /// (<paramref name="jumpSettled"/> 비트가 꺼진 것)을 미결로 둔다 — 서버가 곧 늦게라도 받아 줄 날갯짓이다. 장부는 매번 새로 채운다.
        /// 이어서 재생 틱마다 <see cref="Resolve"/>를 부르면 서버와 같은 규칙으로 가장 이른 틱에 들어간다. 하나라도 넣었으면 true.
        /// </summary>
        public bool NoteUnsettled(InputBuffer buffer, long anchorTick, uint jumpPressed, uint jumpSettled, uint dashPressed, uint dashSettled)
        {
            if (buffer.LateOneShotWindow <= 0)
            {
                return false;
            }
            buffer.Flaps.Pending.Clear();
            buffer.Flaps.Resolved.Clear();
            buffer.Dashes.Pending.Clear();
            buffer.Dashes.Resolved.Clear();
            uint jumps = jumpPressed & ~jumpSettled;
            uint dashes = dashPressed & ~dashSettled;
            for (int i = 0; i < HistoryTicks; i++)
            {
                uint bit = 1u << i;
                if ((jumps & bit) != 0) buffer.Flaps.Pending.Add(anchorTick - i);
                if ((dashes & bit) != 0) buffer.Dashes.Pending.Add(anchorTick - i);
            }
            return (jumps | dashes) != 0;
        }

        /// <summary>
        /// 이번 틱 커맨드(<see cref="InputBuffer.Current"/>, 호출자가 null 아님을 보장)가 확정된 뒤 부른다.
        /// 살릴 것이 있으면 Current를 <b>사본으로 바꿔</b> 켠다 — 받은 커맨드 객체는 고치지 않는다.
        /// </summary>
        public void Resolve(InputBuffer buffer, long tick, OneShotReadiness readiness)
        {
            if (buffer.LateOneShotWindow <= 0)
            {
                return;
            }
            ResolveKind(buffer, buffer.Flaps, tick, readiness, isDash: false);
            ResolveKind(buffer, buffer.Dashes, tick, readiness, isDash: true);
        }

        /// <summary>받은 발사 하나(누른 틱과 그때 조준 각도)를 기억한다. <see cref="Note"/>처럼 번호 거르기보다 먼저 부른다.</summary>
        public void NoteFire(InputBuffer buffer, long tick, float aimYaw, long serverTick)
        {
            if (buffer.LateFireWindow <= 0)
            {
                return;
            }
            NoteOne(buffer.Fires, tick, serverTick);
            if (buffer.Fires.Pending.Contains(tick) && buffer.FireAims.ContainsKey(tick) == false)
            {
                buffer.FireAims.Add(tick, aimYaw);
            }
        }

        /// <summary>
        /// 늦게 온 발사를 이번 틱에 쏠지 정한다(spec 2026-12-27 §1). 날갯짓과 다른 점: 옛것부터 하나만 받는다 —
        /// 연사 대기 때문에 쏜 사람 화면에서 실제로 나간 것은 먼저 누른 쪽이다. 방향은 누른 순간의 조준을 쓴다.
        /// 호출자는 <see cref="InputBuffer.Current"/>가 null 아님을 보장한다.
        /// </summary>
        public void ResolveFire(GameFramework.World.Entity body, InputBuffer buffer, long tick)
        {
            if (buffer.LateFireWindow <= 0)
            {
                return;
            }
            var ledger = buffer.Fires;
            scratch.Clear();
            foreach (long t in ledger.Pending)
            {
                if (t >= tick) break;
                scratch.Add(t);
            }

            bool rescued = false;
            foreach (long t in scratch)
            {
                if (tick - t > buffer.LateFireWindow)
                {
                    ConcludeFire(buffer, t, OneShotOutcome.Expired);
                }
                else if (FireStillValid(body, t, tick) == false)
                {
                    ConcludeFire(buffer, t, OneShotOutcome.Invalid);
                }
                else
                {
                    PressFire(buffer, t, t);
                    ConcludeFire(buffer, t, OneShotOutcome.Rescued);
                    ledger.Lateness[System.Math.Min(tick - t, HistoryTicks)]++;
                    rescued = true;
                    break;   // 남은 것은 다음 틱에 — 그때는 방금 쏜 것의 연사 대기에 걸린다
                }
            }

            if (rescued)
            {
                if (ledger.Pending.Contains(tick)) ConcludeFire(buffer, tick, OneShotOutcome.Superseded);
            }
            else if (buffer.Current.Fire)
            {
                ConcludeFire(buffer, tick, OneShotOutcome.OnTime);
            }
            else if (ledger.Pending.Contains(tick))
            {
                PressFire(buffer, tick, null);
                ConcludeFire(buffer, tick, OneShotOutcome.BitRecovered);
            }

            ForgetOld(ledger, tick);
        }

        //  누른 틱부터 지금까지 한 번도 빠짐없이 쏠 수 있었나. 직전 틱 끝에 맞았을 수도 있어 지금 상태도 본다.
        private static bool FireStillValid(GameFramework.World.Entity body, long pressedTick, long tick)
        {
            var readiness = body.Get<OneShotReadiness>();
            var gun = body.Get<KnockbackGun>();
            if (readiness == null || gun == null || gun.Ammo < 1 || pressedTick < gun.CooldownEndTick
                || KnockbackFireSystem.CanAct(body, tick) == false)
            {
                return false;
            }
            for (long t = pressedTick; t < tick; t++)
            {
                if (readiness.FireReady(t) == false) return false;
            }
            return true;
        }

        private static void PressFire(InputBuffer buffer, long pressedTick, long? lateFrom)
        {
            var copy = buffer.Current.Clone();
            copy.Fire = true;
            copy.AimYaw = buffer.FireAims[pressedTick];
            copy.FirePressedTick = lateFrom;
            buffer.Current = copy;
        }

        private static void ConcludeFire(InputBuffer buffer, long tick, OneShotOutcome outcome)
        {
            Conclude(buffer.Fires, tick, outcome);
            buffer.FireAims.Remove(tick);
        }

        private static void NoteOne(OneShotLedger ledger, long tick, long serverTick)
        {
            if (tick > serverTick + HistoryTicks || tick < serverTick - HistoryTicks)
            {
                return;
            }
            if (ledger.Resolved.ContainsKey(tick))
            {
                return;
            }
            ledger.Pending.Add(tick);
        }

        private void ResolveKind(InputBuffer buffer, OneShotLedger ledger, long tick, OneShotReadiness readiness, bool isDash)
        {
            int window = buffer.LateOneShotWindow;
            bool pressedNow = isDash ? buffer.Current.Dash : buffer.Current.Jump;

            if (pressedNow)
            {
                Conclude(ledger, tick, OneShotOutcome.OnTime);
            }
            else if (ledger.Pending.Contains(tick))
            {
                //  적용이 꺼진 측정 판은 main과 같아야 한다 — main은 커맨드가 유실된 틱의 날갯짓을 모른다.
                if (buffer.LateOneShotApply)
                {
                    Press(buffer, isDash, null);
                    Conclude(ledger, tick, OneShotOutcome.BitRecovered);
                    pressedNow = true;
                }
                else
                {
                    Conclude(ledger, tick, OneShotOutcome.Dropped);
                    ledger.Lateness[0]++;
                }
            }

            scratch.Clear();
            foreach (long t in ledger.Pending)
            {
                if (t >= tick) break;
                scratch.Add(t);
            }

            long chosen = long.MinValue;
            for (int i = scratch.Count - 1; i >= 0; i--)
            {
                long t = scratch[i];
                if (tick - t > window)
                {
                    Conclude(ledger, t, OneShotOutcome.Expired);
                }
                else if (pressedNow || chosen != long.MinValue)
                {
                    //  날갯짓은 세로 속도를 덮어써서 더 새 것 앞의 옛것은 결과에 안 남는다. 대시는 덮어쓰기가 아니라 만료로 센다.
                    Conclude(ledger, t, isDash ? OneShotOutcome.Expired : OneShotOutcome.Superseded);
                }
                else if ((!Ready(readiness, t, isDash) || !Ready(readiness, tick - 1, isDash))
                         && !(isDash && FreedByFlap(buffer, readiness, t, tick)))
                {
                    Conclude(ledger, t, OneShotOutcome.Invalid);
                }
                else
                {
                    chosen = t;
                    if (buffer.LateOneShotApply)
                    {
                        Press(buffer, isDash, t);
                        Conclude(ledger, t, OneShotOutcome.Rescued);
                    }
                    else
                    {
                        Conclude(ledger, t, OneShotOutcome.Dropped);
                    }
                    ledger.Lateness[System.Math.Min(tick - t, HistoryTicks)]++;
                }
            }

            ForgetOld(ledger, tick);
        }

        private void ForgetOld(OneShotLedger ledger, long tick)
        {
            scratch.Clear();
            foreach (var pair in ledger.Resolved)
            {
                if (pair.Key < tick - HistoryTicks) scratch.Add(pair.Key);
            }
            foreach (long t in scratch)
            {
                ledger.Resolved.Remove(t);
            }
        }

        private static bool Ready(OneShotReadiness readiness, long tick, bool isDash)
        {
            if (readiness == null) return false;
            return isDash ? readiness.DashReady(tick) : readiness.FlapReady(tick);
        }

        //  첫 대시를 날갯짓으로 끊고 바로 다시 지른 대시. 그 날갯짓도 늦었으면 서버는 아직 첫 대시 중이라 "못 받는 틱"으로 적혀 있다.
        //  마지막 대시와 이번 대시 사이에 그 대시를 끊을 만한 날갯짓이 있었다면 누른 사람 화면에선 이미 끊긴 뒤였다.
        //  막 시작한 대시에 무시된 날갯짓은 치지 않는다 — 치면 대시 중에 헛누른 대시가 뒤늦게 나간다.
        private static bool FreedByFlap(InputBuffer buffer, OneShotReadiness readiness, long pressedTick, long tick)
        {
            if (readiness == null
                || !(readiness.DashReady(pressedTick) || readiness.DashAfterFlapReady(pressedTick))
                || !(readiness.DashReady(tick - 1) || (buffer.Current.Jump && readiness.DashAfterFlapReady(tick - 1))))
            {
                return false;
            }
            long dash = LastPressed(buffer.Dashes, pressedTick, countSuperseded: false);
            //  더 새 날갯짓에 밀린 것도 누른 사람 화면에선 대시를 끊었다.
            long flap = LastPressed(buffer.Flaps, pressedTick, countSuperseded: true);
            return dash != long.MinValue && flap != long.MinValue && flap - dash >= readiness.DashGuardTicks;
        }

        private static long LastPressed(OneShotLedger ledger, long upTo, bool countSuperseded)
        {
            long last = long.MinValue;
            foreach (var pair in ledger.Resolved)
            {
                bool accepted = pair.Value == OneShotOutcome.OnTime || pair.Value == OneShotOutcome.BitRecovered || pair.Value == OneShotOutcome.Rescued
                                || (countSuperseded && pair.Value == OneShotOutcome.Superseded);
                if (accepted && pair.Key <= upTo && pair.Key > last) last = pair.Key;
            }
            return last;
        }

        private static void Press(InputBuffer buffer, bool isDash, long? lateFrom)
        {
            var copy = buffer.Current.Clone();
            if (isDash)
            {
                copy.Dash = true;
                copy.DashPressedTick = lateFrom;
            }
            else
            {
                copy.Jump = true;
                copy.JumpPressedTick = lateFrom;
            }
            buffer.Current = copy;
        }

        private static void Conclude(OneShotLedger ledger, long tick, OneShotOutcome outcome)
        {
            ledger.Pending.Remove(tick);
            ledger.Resolved[tick] = outcome;
            ledger.Counts[(int)outcome]++;
        }
    }
}
