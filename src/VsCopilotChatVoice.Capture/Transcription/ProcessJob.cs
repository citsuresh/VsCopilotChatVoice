using System;
using System.Runtime.InteropServices;

namespace VsCopilotChatVoice.Capture
{
    // Adapted from VoiceType ChildProcessJob.cs, revision 7c0b6f8, with user permission. One job per request:
    // closing it ends the engine and any process it started, so cancellation or a crash cannot leave engine
    // work running. It only ever contains the process this request started, never another instance's engine.
    internal sealed class ProcessJob : IDisposable
    {
        private IntPtr handle;

        internal ProcessJob()
        {
            handle = CreateJobObject(IntPtr.Zero, null);
            if (handle == IntPtr.Zero)
                throw new InvalidOperationException("CreateJobObject failed (Win32 error " + Marshal.GetLastWin32Error() + ").");

            JobObjectExtendedLimitInformation info = new JobObjectExtendedLimitInformation();
            info.BasicLimitInformation.LimitFlags = KillOnJobClose;
            int length = Marshal.SizeOf(typeof(JobObjectExtendedLimitInformation));
            IntPtr infoPointer = Marshal.AllocHGlobal(length);
            try
            {
                Marshal.StructureToPtr(info, infoPointer, false);
                if (!SetInformationJobObject(handle, ExtendedLimitInformationClass, infoPointer, (uint)length))
                {
                    int error = Marshal.GetLastWin32Error();
                    Dispose();
                    throw new InvalidOperationException("SetInformationJobObject failed (Win32 error " + error + ").");
                }
            }
            finally
            {
                Marshal.FreeHGlobal(infoPointer);
            }
        }

        internal bool Assign(IntPtr processHandle)
        {
            return handle != IntPtr.Zero && processHandle != IntPtr.Zero && AssignProcessToJobObject(handle, processHandle);
        }

        public void Dispose()
        {
            IntPtr value = handle;
            handle = IntPtr.Zero;
            if (value != IntPtr.Zero) CloseHandle(value);
        }

        private const int ExtendedLimitInformationClass = 9;
        private const uint KillOnJobClose = 0x2000;

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern IntPtr CreateJobObject(IntPtr attributes, string? name);

        [DllImport("kernel32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool SetInformationJobObject(IntPtr job, int informationClass, IntPtr information, uint length);

        [DllImport("kernel32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool AssignProcessToJobObject(IntPtr job, IntPtr process);

        [DllImport("kernel32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool CloseHandle(IntPtr value);

        [StructLayout(LayoutKind.Sequential)]
        private struct JobObjectBasicLimitInformation
        {
            public long PerProcessUserTimeLimit;
            public long PerJobUserTimeLimit;
            public uint LimitFlags;
            public UIntPtr MinimumWorkingSetSize;
            public UIntPtr MaximumWorkingSetSize;
            public uint ActiveProcessLimit;
            public UIntPtr Affinity;
            public uint PriorityClass;
            public uint SchedulingClass;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct IoCounters
        {
            public ulong ReadOperationCount;
            public ulong WriteOperationCount;
            public ulong OtherOperationCount;
            public ulong ReadTransferCount;
            public ulong WriteTransferCount;
            public ulong OtherTransferCount;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct JobObjectExtendedLimitInformation
        {
            public JobObjectBasicLimitInformation BasicLimitInformation;
            public IoCounters IoInfo;
            public UIntPtr ProcessMemoryLimit;
            public UIntPtr JobMemoryLimit;
            public UIntPtr PeakProcessMemoryUsed;
            public UIntPtr PeakJobMemoryUsed;
        }
    }
}
