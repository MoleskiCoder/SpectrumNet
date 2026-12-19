namespace SpectrumNet
{
    using EightBit;

    internal abstract class AbstractBuzzer : Device
    {
        private readonly ITimings _timings;
        protected readonly int _audioFrequency;

        protected float LowLevel = -0.5f;
        protected float HighLevel = +0.5f;

        protected readonly float[] _buffer;

        private int _lastSample;    // position in buffer

        private float _filterState;
        private readonly float _filterAlpha;

        private double _lastCyclePosition; // exact fractional sample position
        private double _sampleAccumulator; // accumulated level * time for current sample
        private int _currentSample;        // integer index into _buffer

        protected float _lastLevel;

        protected float SampleLength => (float)this._audioFrequency / this._timings.CpuClockRate;

        protected ulong SamplesPerFrame => (ulong)((float)this._audioFrequency / this._timings.FramesPerSecond);

        protected AbstractBuzzer(int audioFrequency, ITimings timings)
        {
            this._timings = timings;
            this._audioFrequency = audioFrequency;
            this._lastLevel = this.LowLevel;

            const float cutoffHz = 5000.0f;
            var dt = 1.0f / this._audioFrequency;
            var rc = 1.0f / (2.0f * MathF.PI * cutoffHz);
            this._filterAlpha = dt / (rc + dt);

            this._buffer = new float[this.SamplesPerFrame];
            this.RaisedPOWER += this.AbstractBuzzer_RaisedPOWER;
            this.LoweringPOWER += this.AbstractBuzzer_LoweringPOWER;
        }

        private void AbstractBuzzer_RaisedPOWER(object? sender, EventArgs e)
        {
            this.Initialise();
        }

        private void AbstractBuzzer_LoweringPOWER(object? sender, EventArgs e)
        {
            this.Terminate();
        }

        public virtual void Initialise() => this.Start();

        public virtual void Terminate() => this.Stop();

        protected abstract void PlayBuffer();

        protected abstract void Flush();

        protected abstract void Clear();

        protected abstract void Stop();

        protected abstract void Start();

        public void Buzz(PinLevel state, int cycle)
        {
            var level = state.Raised() ? HighLevel : LowLevel;
            var targetPosition = cycle * (double)this.SampleLength;
            this.AdvanceTo(targetPosition, this._lastLevel);
            this._lastLevel = level;
        }

        public void EndFrame()
        {
            this.AdvanceTo(this._buffer.Length, this._lastLevel);
            this.ApplyLowPassFilter();
            this.PlayBuffer();

            this._lastCyclePosition = 0.0;
            this._sampleAccumulator = 0.0;
            this._currentSample = 0;
        }

        private void AdvanceTo(double targetPosition, float level)
        {
            if (targetPosition > this._buffer.Length)
                targetPosition = this._buffer.Length;

            if (targetPosition <= this._lastCyclePosition)
                return;

            while (this._currentSample < this._buffer.Length)
            {
                double sampleEnd = this._currentSample + 1.0;

                if (targetPosition <= sampleEnd)
                {
                    // Transition happens inside this sample
                    this._sampleAccumulator += level * (targetPosition - this._lastCyclePosition);
                    this._lastCyclePosition = targetPosition;
                    break;
                }
                else
                {
                    // Fill the remainder of this sample and commit it
                    this._sampleAccumulator += level * (sampleEnd - this._lastCyclePosition);
                    this._buffer[this._currentSample] = (float)this._sampleAccumulator;
                    this._sampleAccumulator = 0.0;
                    this._lastCyclePosition = sampleEnd;
                    this._currentSample++;
                }
            }
        }

        private void ApplyLowPassFilter()
        {
            var state = this._filterState;
            var alpha = this._filterAlpha;
            for (int i = 0; i < this._buffer.Length; i++)
            {
                state += alpha * (this._buffer[i] - state);
                this._buffer[i] = state;
            }
            this._filterState = state;
        }

        private void FillBuffer(int from, int to, float value)
        {
            var samples = this._buffer.AsSpan();
            var section = samples[from..to];
            section.Fill(value);
        }

        private int Sample(int cycle) => (int)(cycle * this.SampleLength);
    }
}
