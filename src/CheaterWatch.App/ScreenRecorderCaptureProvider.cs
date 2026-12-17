using System.IO;
using CheaterWatch.Core.Abstractions;
using ScreenRecorderLib;

namespace CheaterWatch.App;

public sealed class ScreenRecorderCaptureProvider : IGameCaptureProvider
{
    public async Task<IGameCaptureSession> StartAsync(
        IntPtr windowHandle,
        string outputPath,
        CancellationToken cancellationToken = default)
    {
        if (windowHandle == IntPtr.Zero)
        {
            throw new ArgumentException("A valid game window is required.", nameof(windowHandle));
        }

        var session = new ScreenRecorderCaptureSession(CreateWindowRecorder(windowHandle));
        try
        {
            await session.StartAsync(outputPath, cancellationToken).ConfigureAwait(false);
            return session;
        }
        catch
        {
            await session.DisposeAsync().ConfigureAwait(false);
            throw;
        }
    }

    private static Recorder CreateWindowRecorder(IntPtr windowHandle)
    {
        var options = RecorderOptions.Default;
        options.SourceOptions.RecordingSources = [new WindowRecordingSource(windowHandle)];
        options.VideoEncoderOptions.Encoder = new H264VideoEncoder();
        options.AudioOptions.IsAudioEnabled = false;
        return Recorder.CreateRecorder(options);
    }

    private sealed class ScreenRecorderCaptureSession(Recorder recorder) : IGameCaptureSession
    {
        private readonly TaskCompletionSource _started = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private readonly TaskCompletionSource _completed = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private Exception? _failure;
        private bool _disposed;

        public async Task StartAsync(string outputPath, CancellationToken cancellationToken)
        {
            SubscribeToRecorderEvents();
            recorder.Record(outputPath);
            await _started.Task.WaitAsync(TimeSpan.FromSeconds(20), cancellationToken).ConfigureAwait(false);
        }

        public async Task StopAsync(CancellationToken cancellationToken = default)
        {
            if (recorder.Status is RecorderStatus.Recording or RecorderStatus.Paused)
            {
                recorder.Stop();
            }

            await _completed.Task.WaitAsync(TimeSpan.FromSeconds(30), cancellationToken).ConfigureAwait(false);
            if (_failure is not null)
            {
                throw new IOException("The capture provider failed to finalize the recording.", _failure);
            }
        }

        public ValueTask DisposeAsync()
        {
            if (_disposed)
            {
                return ValueTask.CompletedTask;
            }

            _disposed = true;
            UnsubscribeFromRecorderEvents();
            recorder.Dispose();
            return ValueTask.CompletedTask;
        }

        private void SubscribeToRecorderEvents()
        {
            recorder.OnStatusChanged += OnStatusChanged;
            recorder.OnRecordingFailed += OnRecordingFailed;
            recorder.OnRecordingComplete += OnRecordingComplete;
        }

        private void UnsubscribeFromRecorderEvents()
        {
            recorder.OnStatusChanged -= OnStatusChanged;
            recorder.OnRecordingFailed -= OnRecordingFailed;
            recorder.OnRecordingComplete -= OnRecordingComplete;
        }

        private void OnStatusChanged(object? sender, RecordingStatusEventArgs args)
        {
            if (args.Status == RecorderStatus.Recording)
            {
                _started.TrySetResult();
            }
        }

        private void OnRecordingFailed(object? sender, RecordingFailedEventArgs args)
        {
            CompleteRecording(new IOException(args.Error));
        }

        private void OnRecordingComplete(object? sender, RecordingCompleteEventArgs args) =>
            CompleteRecording();

        private void CompleteRecording(Exception? failure = null)
        {
            if (failure is not null)
            {
                _failure = failure;
                _started.TrySetException(failure);
            }

            _completed.TrySetResult();
        }
    }
}
