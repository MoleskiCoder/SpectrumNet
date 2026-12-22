namespace SpectrumNet
{
    using SDL3;
    using System.Diagnostics;

    internal sealed class Board : AbstractBoard
    {
        // 48K ROM LD-BYTES entry point, trapped for instant tape loading
        private const ushort LdBytesAddress = 0x0556;

        private TapeFile? _tape;

        public Board(EightBit.ILogger logger, Configuration configuration)
        : base(logger, configuration)
        {
            this.Sound = new Buzzer(this.Timings);
            this.ULA = new Ula(this);
        }

        public AbstractUla<uint, SDL.Keycode> ULA { get; }

        public AbstractBuzzer Sound { get; }

        public override void Initialize()
        {
            base.Initialize();
            var romDirectory = this.Settings.RomDirectory;
            this.Plug(romDirectory + "\\48.rom");	// ZX Spectrum Basic
            this._labels.Parse($"{romDirectory}\\48.sym");
            this.ULA.Proceed += this.ULA_Proceed;
            this.RaisedPOWER += this.Board_RaisedPOWER;
            this.LoweringPOWER += this.Board_LoweringPOWER;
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

        public void LoadSna(string path)
        {
            var sna = new SnaFile(path);
            sna.Load(this);
        }

        public void LoadZ80(string path)
        {
            var z80 = new Z80File(path);
            z80.Load(this);
        }

        public void InsertTape(string path)
        {
            this.Logger.Inform($"Inserting tape: {path}");
            var tape = TapeFile.Create(path);
            tape.Read();
            if (this._tape is null)
            {
                this.Logger.Debug("Adding tape trap");
                this.CPU.ExecutingInstruction += this.CPU_CheckTapeTrap;
            }

            this._tape = tape;
        }

        public void EjectTape()
        {
            if (this._tape is not null)
            {
                this.Logger.Debug("Removing tape trap");
                this.CPU.ExecutingInstruction -= this.CPU_CheckTapeTrap;
            }

            this._tape = null;
        }

        public void RenderLines() => this.ULA.RenderLines();

        private void ULA_Proceed(object? sender, EventArgs e) => this.RunCycle();

        private void CPU_CheckTapeTrap(object? sender, EventArgs e)
        {
            if (this.CPU.PC.Joined == LdBytesAddress)
            {
                this.LoadTapeBlock();
            }
        }

        private void LoadTapeBlock()
        {
            this.Logger.Inform("Loading tape block...");

            Debug.Assert(this._tape is not null, "No tape has been inserted.");

            // LD-BYTES entry conditions:
            // * A = expected flag byte, carry set for LOAD (reset for VERIFY)
            // * IX = destination
            // * DE = length.

            var success = false;
            if (this._tape.TryNextBlock(out var block) && (block.Length >= 2) && (block[0] == this.CPU.A))
            {
                var available = block.Length - 2;   // Exclude the flag and checksum bytes
                var requested = this.CPU.DE.Joined;
                success = available >= requested;
                var loading = this.CPU.Carry() != 0;
                if (success && loading)
                {
                    for (var i = 0; i < requested; ++i)
                    {
                        this.Poke(this.CPU.IX.Joined++, block[1 + i]);
                    }
                }
            }

            if (success)
            {
                this.Logger.Inform("Tape block loaded successfully.");
                this.CPU.SetBit(Zilog.StatusBits.CF);
            }
            else
            {
                this.Logger.Warn("Failed to load tape block.");
                this.CPU.ClearBit(Zilog.StatusBits.CF);
            }

            // Emulate LD-BYTES' RET back to its caller
            this.CPU.Return();
        }
    }
}
