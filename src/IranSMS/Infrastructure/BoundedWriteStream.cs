using System;
using System.IO;
using IranSMS.Exceptions;

namespace IranSMS.Infrastructure
{
    internal sealed class BoundedWriteStream : Stream
    {
        private readonly Stream _inner;
        private readonly int _maximumBytes;
        private readonly bool _leaveOpen;
        private long _writtenBytes;

        public BoundedWriteStream(Stream inner, int maximumBytes, bool leaveOpen)
        {
            _inner = inner ?? throw new ArgumentNullException(nameof(inner));
            if (!inner.CanWrite)
            {
                throw new ArgumentException("The inner stream must be writable.", nameof(inner));
            }

            if (maximumBytes <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(maximumBytes));
            }

            _maximumBytes = maximumBytes;
            _leaveOpen = leaveOpen;
        }

        public override bool CanRead { get { return false; } }
        public override bool CanSeek { get { return false; } }
        public override bool CanWrite { get { return true; } }
        public override long Length { get { return _writtenBytes; } }

        public override long Position
        {
            get { return _writtenBytes; }
            set { throw new NotSupportedException(); }
        }

        public override void Flush()
        {
            _inner.Flush();
        }

        public override int Read(byte[] buffer, int offset, int count)
        {
            throw new NotSupportedException();
        }

        public override long Seek(long offset, SeekOrigin origin)
        {
            throw new NotSupportedException();
        }

        public override void SetLength(long value)
        {
            throw new NotSupportedException();
        }

        public override void Write(byte[] buffer, int offset, int count)
        {
            EnsureCapacity(count);
            _inner.Write(buffer, offset, count);
            _writtenBytes += count;
        }

        public override void WriteByte(byte value)
        {
            EnsureCapacity(1);
            _inner.WriteByte(value);
            _writtenBytes++;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && !_leaveOpen)
            {
                _inner.Dispose();
            }

            base.Dispose(disposing);
        }

        private void EnsureCapacity(int nextWriteBytes)
        {
            if (nextWriteBytes < 0 || _writtenBytes > _maximumBytes - nextWriteBytes)
            {
                throw new SmsRequestTooLargeException(_maximumBytes);
            }
        }
    }
}
