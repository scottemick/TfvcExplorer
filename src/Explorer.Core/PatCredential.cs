using System.ComponentModel;
using System.Net.Http.Headers;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;

namespace Explorer.Core;

// SE 12-07-26 Read the existing PowerShell DPAPI blob in the current logon only.
// No credential is written, sent to a worker, logged or accepted on the command line.
public static class PatCredential
{
    [StructLayout(LayoutKind.Sequential)]
    private struct Blob { public int Length; public IntPtr Data; }
    [DllImport("crypt32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CryptUnprotectData(ref Blob input, IntPtr description, IntPtr entropy, IntPtr reserved, IntPtr prompt, int flags, out Blob output);
    [DllImport("kernel32.dll")]
    private static extern IntPtr LocalFree(IntPtr memory);

    public static unsafe AuthenticationHeaderValue ReadHeader(string path)
    {
        if (!OperatingSystem.IsWindows()) throw new PlatformNotSupportedException("DPAPI credentials require their owning Windows logon. Use a session PAT on this platform.");
        var protectedBytes = Convert.FromHexString(File.ReadAllText(path).Trim());
        Blob output = default;
        try
        {
            fixed (byte* data = protectedBytes)
            {
                var input = new Blob { Length = protectedBytes.Length, Data = (IntPtr)data };
                if (!CryptUnprotectData(ref input, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, 1, out output))
                    throw new Win32Exception(Marshal.GetLastWin32Error(), "Cannot open the existing DPAPI credential in this Windows logon.");
            }
            var characters = new ReadOnlySpan<char>((void*)output.Data, output.Length / 2);
            if (characters.Length < 20 || characters.ContainsAny('\r', '\n', '\0')) throw new InvalidOperationException("The saved credential has an unsupported format.");
            var authBytes = new byte[Encoding.UTF8.GetByteCount(characters) + 1];
            authBytes[0] = (byte)':';
            try
            {
                Encoding.UTF8.GetBytes(characters, authBytes.AsSpan(1));
                // HttpClient requires a managed header string. Retain it only for this request.
                return new AuthenticationHeaderValue("Basic", Convert.ToBase64String(authBytes));
            }
            finally { CryptographicOperations.ZeroMemory(authBytes); }
        }
        finally
        {
            CryptographicOperations.ZeroMemory(protectedBytes);
            if (output.Data != IntPtr.Zero)
            {
                CryptographicOperations.ZeroMemory(new Span<byte>((void*)output.Data, output.Length));
                LocalFree(output.Data);
            }
        }
    }
}
