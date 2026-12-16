// language: C#, file: pcs5-core/State/SaveStateManager.cs, target: PCS5 Clean-Room PS2 Emulator
using System.IO.Compression;
using System.Text;
using PCS5.Core.Cpu;
using PCS5.Core.Hardware;
using PCS5.Core.Memory;

namespace PCS5.Core.State;

public static class SaveStateManager
{
    private static readonly byte[] Magic = Encoding.ASCII.GetBytes("PCS5ST01");

    public static void Save(
        string filePath,
        string serial,
        R5900Cpu cpu,
        PS2Bus bus,
        GsRenderer gs,
        Dmac dmac,
        IntcAndTimers intc,
        IopCpu? iopCpu = null,
        Spu2? spu = null)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(filePath)!);
        using var fs = File.Create(filePath);
        using var gz = new GZipStream(fs, CompressionLevel.Fastest);
        using var bw = new BinaryWriter(gz, Encoding.UTF8);

        bw.Write(Magic);
        bw.Write(serial ?? "PS2-DISC");
        bw.Write(DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());

        // CPU State
        bw.Write(cpu.Pc);
        bw.Write(cpu.Hi);
        bw.Write(cpu.Lo);
        bw.Write(cpu.Hi1);
        bw.Write(cpu.Lo1);
        bw.Write(cpu.Sa);
        bw.Write(cpu.Fcr31);
        bw.Write(cpu.TotalInstructions);
        bw.Write(cpu.TotalCycles);

        for (int i = 0; i < 32; i++)
        {
            bw.Write(cpu.GprLo[i]);
            bw.Write(cpu.GprHi[i]);
            bw.Write(cpu.Fpr[i]);
            bw.Write(cpu.Cop0.Regs[i]);
        }

        // IOP CPU state (if available)
        if (iopCpu != null)
        {
            bw.Write((byte)1); // IOP present flag
            bw.Write(iopCpu.Pc);
            bw.Write(iopCpu.Lo);
            bw.Write(iopCpu.Hi);
        }
        else
        {
            bw.Write((byte)0); // IOP not saved
        }

        // SPU2 state (if available)
        if (spu != null)
        {
            bw.Write((byte)1); // SPU2 present flag
        }
        else
        {
            bw.Write((byte)0); // SPU2 not saved
        }

        // Memory
        bw.Write(bus.Ram.Length);
        bw.Write(bus.Ram);
        bw.Write(bus.Scratchpad.Length);
        bw.Write(bus.Scratchpad);

        // GS VRAM & key registers
        bw.Write(gs.Vram.Length);
        bw.Write(gs.Vram);
        bw.Write(gs.Frame1);
        bw.Write(gs.Zbuf1);
        bw.Write(gs.XyOffset1);
        bw.Write(gs.Scissor1);
        bw.Write(gs.Prim);
        bw.Write(gs.Rgbaq);
        bw.Write(gs.Test1);
        bw.Write(gs.Alpha1);

        // INTC & Timers
        bw.Write(intc.IStat);
        bw.Write(intc.IMask);
        for (int i = 0; i < 4; i++)
        {
            bw.Write(intc.TimerCount[i]);
            bw.Write(intc.TimerMode[i]);
            bw.Write(intc.TimerComp[i]);
            bw.Write(intc.TimerHold[i]);
        }

        // DMAC channels
        bw.Write(dmac.DmaCtrl);
        bw.Write(dmac.DmaStat);
        bw.Write(dmac.DmaPcr);
        for (int i = 0; i < dmac.Channels.Length; i++)
        {
            bw.Write(dmac.Channels[i].Chcr);
            bw.Write(dmac.Channels[i].Madr);
            bw.Write(dmac.Channels[i].Qwc);
            bw.Write(dmac.Channels[i].Tadr);
        }
    }

    public static bool Load(
        string filePath,
        R5900Cpu cpu,
        PS2Bus bus,
        GsRenderer gs,
        Dmac dmac,
        IntcAndTimers intc,
        IopCpu? iopCpu = null,
        Spu2? spu = null)
    {
        if (!File.Exists(filePath)) return false;

        using var fs = File.OpenRead(filePath);
        using var gz = new GZipStream(fs, CompressionMode.Decompress);
        using var br = new BinaryReader(gz, Encoding.UTF8);

        byte[] magic = br.ReadBytes(8);
        if (!magic.AsSpan().SequenceEqual(Magic))
            throw new InvalidDataException("Arquivo de Save State inválido para PCS5.");

        _ = br.ReadString(); // serial
        _ = br.ReadInt64();  // timestamp

        cpu.Pc = br.ReadUInt32();
        cpu.Hi = br.ReadUInt64();
        cpu.Lo = br.ReadUInt64();
        cpu.Hi1 = br.ReadUInt64();
        cpu.Lo1 = br.ReadUInt64();
        cpu.Sa = br.ReadUInt32();
        cpu.Fcr31 = br.ReadUInt32();
        cpu.TotalInstructions = br.ReadInt64();
        cpu.TotalCycles = br.ReadInt64();

        for (int i = 0; i < 32; i++)
        {
            cpu.GprLo[i] = br.ReadUInt64();
            cpu.GprHi[i] = br.ReadUInt64();
            cpu.Fpr[i] = br.ReadSingle();
            cpu.Cop0.Regs[i] = br.ReadUInt32();
        }

        // Read IOP CPU state (if saved)
        byte iopPresent = br.ReadByte();
        if (iopPresent == 1 && iopCpu != null)
        {
            iopCpu.Pc = br.ReadUInt32();
            iopCpu.Lo = (uint)br.ReadUInt64();
            iopCpu.Hi = (uint)br.ReadUInt64();
        }

        // Read SPU2 state (if saved)
        _ = br.ReadByte(); // SPU2 present flag (not fully implemented)

        int ramLen = br.ReadInt32();
        byte[] ramData = br.ReadBytes(ramLen);
        Buffer.BlockCopy(ramData, 0, bus.Ram, 0, Math.Min(ramLen, bus.Ram.Length));

        int spLen = br.ReadInt32();
        byte[] spData = br.ReadBytes(spLen);
        Buffer.BlockCopy(spData, 0, bus.Scratchpad, 0, Math.Min(spLen, bus.Scratchpad.Length));

        int vramLen = br.ReadInt32();
        byte[] vramData = br.ReadBytes(vramLen);
        Buffer.BlockCopy(vramData, 0, gs.Vram, 0, Math.Min(vramLen, gs.Vram.Length));

        gs.Frame1 = br.ReadUInt64();
        gs.Zbuf1 = br.ReadUInt64();
        gs.XyOffset1 = br.ReadUInt64();
        gs.Scissor1 = br.ReadUInt64();
        gs.Prim = br.ReadUInt64();
        gs.Rgbaq = br.ReadUInt64();
        gs.Test1 = br.ReadUInt64();
        gs.Alpha1 = br.ReadUInt64();

        intc.IStat = br.ReadUInt32();
        intc.IMask = br.ReadUInt32();
        for (int i = 0; i < 4; i++)
        {
            intc.TimerCount[i] = br.ReadUInt32();
            intc.TimerMode[i] = br.ReadUInt32();
            intc.TimerComp[i] = br.ReadUInt32();
            intc.TimerHold[i] = br.ReadUInt32();
        }

        dmac.DmaCtrl = br.ReadUInt32();
        dmac.DmaStat = br.ReadUInt32();
        dmac.DmaPcr = br.ReadUInt32();
        for (int i = 0; i < dmac.Channels.Length; i++)
        {
            dmac.Channels[i].Chcr = br.ReadUInt32();
            dmac.Channels[i].Madr = br.ReadUInt32();
            dmac.Channels[i].Qwc = br.ReadUInt32();
            dmac.Channels[i].Tadr = br.ReadUInt32();
        }

        return true;
    }
}
