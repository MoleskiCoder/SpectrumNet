namespace SpectrumNet.UnitTests
{
    internal sealed class SealedBoard : AbstractBoard
    {
        private readonly SealedUla _ula;
        private readonly SealedBuzzer _sound;

        public SealedBoard(EightBit.ILogger logger, Configuration configuration)
        : base(logger, configuration)
        {
            this._sound = new SealedBuzzer(configuration.Timings, 44100);
            this._ula = new SealedUla(this);
            this.RaisedPOWER += this.Board_RaisedPOWER;
            this.LoweringPOWER += this.Board_LoweringPOWER;
        }

        public AbstractUla<uint, byte> ULA => this._ula;

        public AbstractBuzzer Sound => this._sound;

        public override void Initialize()
        {
            base.Initialize();
            var romDirectory = this.Settings.RomDirectory;
            this.Plug(romDirectory + "\\48.rom");	// ZX Spectrum Basic
            this.ULA.Proceed += this.ULA_Proceed;
        }

        private void Board_RaisedPOWER(object? sender, EventArgs e)
        {
            this.Sound.RaisePOWER();
            this.ULA.RaisePOWER();
        }

        private void Board_LoweringPOWER(object? sender, EventArgs e)
        {
            this.ULA.LowerPOWER();
            this.Sound.LowerPOWER();
        }

        private void ULA_Proceed(object? sender, EventArgs e) => this.RunCycle();
    }
}
