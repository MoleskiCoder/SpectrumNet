namespace SpectrumNet
{
    using System.Diagnostics;

    internal class AbstractBoard : EightBit.Bus
    {
        private readonly EightBit.ILogger _logger;

        protected readonly Zilog.Labels _labels;
        protected readonly Zilog.Disassembler? _disassembler;
        protected bool Disassembling => this._logger.Debugging;

        protected readonly EightBit.MemoryMapping _romMapping;
        protected readonly EightBit.MemoryMapping _vramMapping;
        protected readonly EightBit.MemoryMapping _wramMapping;

        protected readonly List<Expansion> _expansions = [];

        private int _allowed;

        public int NumberOfExpansions => this._expansions.Count;

        protected AbstractBoard(EightBit.ILogger logger, Configuration configuration)
        {
            this._logger = logger;
            this._labels = new Zilog.Labels(logger);
            this.Settings = configuration;

            this.CPU = new Zilog.Z80(this, this.Ports);
            this._disassembler = new Zilog.Disassembler(this, this._labels);

            this._romMapping = new(this.ROM, 0x0000, 0xffff, EightBit.AccessLevel.ReadOnly);
            this._vramMapping = new(this.VRAM, 0x4000, 0xffff, EightBit.AccessLevel.ReadWrite);
            this._wramMapping = new(this.WRAM, 0x8000, 0xffff, EightBit.AccessLevel.ReadWrite);
        }

        protected EightBit.ILogger Logger => this._logger;

        protected Configuration Settings { get; }

        public ITimings Timings => this.Settings.Timings;

        public Zilog.Z80 CPU { get; }

        public EightBit.InputOutput Ports { get; } = new EightBit.InputOutput();

        public EightBit.Rom ROM { get; } = new EightBit.Rom();

        public EightBit.Ram VRAM { get; } = new EightBit.Ram(0x4000);

        public EightBit.Ram WRAM { get; } = new EightBit.Ram(0x8000);

        public override void Initialize()
        {
            if (this.Disassembling)
            {
                this.CPU.ExecutingInstruction += this.CPU_ExecutingInstruction;
            }
            this.RaisedPOWER += this.AbstractBoard_RaisedPOWER;
            this.LoweringPOWER += this.AbstractBoard_LoweringPOWER;
        }

        private void AbstractBoard_RaisedPOWER(object? sender, EventArgs e)
        {
            this.CPU.RaisePOWER();
            this.CPU.RaiseINT();
            this.CPU.RaiseNMI();

            foreach (var expansion in this._expansions)
            {
                expansion.RaisePOWER();
            }

            this.RunPowerOnReset();
        }

        private void AbstractBoard_LoweringPOWER(object? sender, EventArgs e)
        {
            foreach (var expansion in this._expansions)
            {
                expansion.LowerPOWER();
            }

            this.CPU.LowerPOWER();
        }

        private void RunPowerOnReset()
        {
            this.CPU.RaiseRESET();
            this.CPU.LowerRESET();
            this._allowed = this.Timings.PowerOnResetCycles - 1;
            this.RunCycle();
            this.CPU.RaiseRESET();
        }

        public void Plug(string path) => this.ROM.Load(path);

        public void Plug(Expansion expansion) => this._expansions.Add(expansion);

        public Expansion Expansion(int i) => this._expansions[i];

        public override EightBit.MemoryMapping Mapping(ushort absolute)
        {
            if (absolute < 0x4000)
            {
                return this._romMapping;
            }

            if (absolute < 0x8000)
            {
                return this._vramMapping;
            }

            return this._wramMapping;
        }

        private void CPU_ExecutingInstruction(object? sender, System.EventArgs e)
        {
            Debug.Assert(this._disassembler is not null, "Disassembler has not been initialized.");
            var state = Zilog.Disassembler.State(this.CPU);
            var disassembly = this._disassembler.Disassemble(this.CPU);
            //var label = this._disassembler.BuildLabel(this.CPU.PC.Joined);
            //var expandedLabel = string.IsNullOrEmpty(label) ? string.Empty : $"{label}: ";
            System.Console.WriteLine($"{state} {disassembly}");
            //System.Console.WriteLine($"{state} {expandedLabel}{disassembly}");
        }

        protected void RunCycle()
        {
            var taken = this.CPU.Run(++this._allowed);
            this._allowed -= taken;
        }
    }
}
