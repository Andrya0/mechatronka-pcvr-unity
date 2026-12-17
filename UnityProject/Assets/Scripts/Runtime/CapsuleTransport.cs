using System;
using System.IO;
using System.IO.MemoryMappedFiles;
using System.Net;
using System.Net.Sockets;
using System.Threading;

namespace Mechatronka
{
    public enum CapsuleProfile { Off, Preview, Xdof2, Xdof4, FuturiftUdp }

    public sealed class CapsuleTransport : IDisposable
    {
        public const string PreviewMap = "Mechatronka.CapsulePreview.v2";
        public const string XdofMap = "2DOFMemoryDataGrabber";
        public const int Xdof2RollSlot = 2;
        public const int MotionBytes = 48, PreviewBytes = 56, FuturiftPort = 6065;
        const double FuturiftHomePitch = -15.0;
        const double FuturiftGain = 4.0;
        const double FuturiftMinPitch = -19.0;

        readonly CapsuleProfile profile;
        readonly MemoryMappedFile map;
        readonly MemoryMappedViewAccessor view;
        readonly UdpClient udp;
        readonly Mutex writer;
        readonly double[] channels = new double[6];
        readonly byte[] packet = new byte[33];
        bool disposed;

        public CapsuleTransport(CapsuleProfile profile)
        {
            this.profile = profile;
            if (profile == CapsuleProfile.Off) return;
            bool isUdp = profile == CapsuleProfile.FuturiftUdp;
            string name = profile == CapsuleProfile.Preview ? PreviewMap : XdofMap;
            string channel = isUdp ? "UDP." + FuturiftPort : name;
            writer = new Mutex(false, "Mechatronka.CapsuleWriter." + channel, out bool created);
            try
            {
                if (!created) throw new IOException("A game instance already owns this capsule channel.");
                if (isUdp)
                {
                    udp = new UdpClient(AddressFamily.InterNetwork);
                    udp.Connect(IPAddress.Loopback, FuturiftPort);
                    return;
                }

                int capacity = profile == CapsuleProfile.Preview ? PreviewBytes : MotionBytes;
                map = MemoryMappedFile.CreateOrOpen(name, capacity);
                view = map.CreateViewAccessor(0, capacity, MemoryMappedFileAccess.Write);
            }
            catch
            {
                udp?.Dispose();
                map?.Dispose();
                writer.Dispose();
                throw;
            }
        }

        public void Send(CapsuleFrame frame)
        {
            if (disposed || profile == CapsuleProfile.Off) return;
            frame = new CapsuleFrame(Limit(frame.Pitch, CapsuleMotion.MaxPitch), Limit(frame.Roll, CapsuleMotion.MaxRoll));
            if (udp != null)
            {
                var target = new CapsuleFrame(
                    Math.Max(FuturiftMinPitch, FuturiftHomePitch + frame.Pitch * FuturiftGain),
                    frame.Roll * FuturiftGain);
                EncodeFuturift(target, packet);
                udp.Send(packet, packet.Length);
                return;
            }
            channels[0] = frame.Pitch;
            bool preview = profile == CapsuleProfile.Preview;
            int rollSlot = preview || profile == CapsuleProfile.Xdof2 ? Xdof2RollSlot : 1;
            channels[rollSlot] = frame.Roll;
            if (preview) view.Write(MotionBytes, 0L);
            view.WriteArray(0, channels, 0, channels.Length);
            if (preview) view.Write(MotionBytes, DateTime.UtcNow.Ticks);
        }

        public void Dispose()
        {
            if (disposed) return;
            try { Send(default); }
            finally
            {
                disposed = true;
                view?.Dispose();
                map?.Dispose();
                udp?.Dispose();
                writer?.Dispose();
            }
        }

        static double Limit(double angle, double limit) =>
            double.IsNaN(angle) || double.IsInfinity(angle) ? 0 : Math.Max(-limit, Math.Min(angle, limit));

        public static void EncodeFuturift(CapsuleFrame frame, byte[] output)
        {
            Array.Clear(output, 0, output.Length);
            output[0] = 255;
            output[1] = 33;
            output[2] = 12;
            output[3] = 3;
            int index = 4;
            int pitch = BitConverter.SingleToInt32Bits((float)frame.Pitch);
            int roll = BitConverter.SingleToInt32Bits((float)frame.Roll);
            ushort crc = 58005;
            crc = UpdateCrc(UpdateCrc(UpdateCrc(crc, 33), 12), 3);
            for (int i = 0; i < 4; i++) WriteValue((byte)(pitch >> (8 * i)));
            for (int i = 0; i < 4; i++) WriteValue((byte)(roll >> (8 * i)));
            for (int i = 0; i < 4; i++) WriteValue(0);
            WriteEscaped((byte)crc);
            WriteEscaped((byte)(crc >> 8));
            output[index] = 254;

            void WriteValue(byte value)
            {
                crc = UpdateCrc(crc, value);
                WriteEscaped(value);
            }

            void WriteEscaped(byte value)
            {
                if (value >= 253)
                {
                    output[index++] = 253;
                    value -= 253;
                }
                output[index++] = value;
            }
        }

        static ushort UpdateCrc(ushort crc, byte value)
        {
            uint x = (uint)((crc >> 8) ^ value) & 255;
            x ^= x >> 4;
            return (ushort)((crc << 8) ^ (x << 12) ^ (x << 5) ^ x);
        }
    }
}
