namespace BORis
{
    // Slots 0 and 1 are Mira's left and right sockets. The other three are on the mat.
    // A, B and C keep their identities even while the operator is carrying a block.
    public sealed class MiraBenchState
    {
        public enum Response { Ok, Silent, Cutout }

        const int Empty = -1;
        const int FullSeam = (1 << 12) - 1;
        const string InService = "Сначала верните блок на коврик";
        readonly int[] slots = { 0, 1, Empty, Empty, 2 };
        readonly bool[] plugs = { true, true };
        readonly bool[] bolts = { true, true, true, true };
        readonly bool shoulderFault;

        // A partial joint belongs to the board, even after closing the case and swapping arms.
        readonly int[] seams = { 0, FullSeam, FullSeam };
        readonly bool[] unlatched = new bool[2];

        public MiraBenchState(bool secondCase = false)
        {
            shoulderFault = secondCase;
            if (secondCase) seams[0] = FullSeam;
        }

        public int At(int slot) => slots[slot];
        public int PlaceOf(int block) => System.Array.IndexOf(slots, block);
        public bool Plugged(int side) => plugs[side];
        public bool Bolted(int i) => bolts[i];
        public int BoltCount { get; private set; } = 4;
        public bool Open { get; private set; }
        public bool Complete => !Open && BoltCount == bolts.Length;

        public int ServiceSlot { get; private set; } = Empty;
        public int ServiceBlock => ServiceSlot == Empty ? Empty : At(ServiceSlot);
        public bool Unlatched(int i) => unlatched[i];
        public bool LidOff { get; private set; }
        public bool BoardOut { get; private set; }
        public int Seam => ServiceBlock == Empty ? 0 : seams[ServiceBlock];
        public int DamagedPin => ServiceBlock != Empty && Seam != FullSeam ? 5 : Empty;

        public string BeginService(int slot)
        {
            if (ServiceSlot != Empty) return InService;
            if (slot < plugs.Length || slot >= slots.Length || At(slot) == Empty)
                return "Выберите блок на коврике";
            ServiceSlot = slot;
            return null;
        }

        public string ToggleClip(int i)
        {
            if (ServiceSlot == Empty) return "Выберите блок на коврике";
            if (LidOff) return "Сначала верните крышку блока";
            if (i < 0 || i >= unlatched.Length) return "Выберите защёлку";
            unlatched[i] = !unlatched[i];
            return null;
        }

        public string ToggleLid()
        {
            if (ServiceSlot == Empty) return "Выберите блок на коврике";
            if (!unlatched[0] || !unlatched[1]) return "Отожмите обе защёлки";
            if (BoardOut) return "Сначала верните плату в корпус";
            LidOff = !LidOff;
            return null;
        }

        public string ToggleBoard()
        {
            if (!LidOff) return "Сначала снимите крышку блока";
            BoardOut = !BoardOut;
            return null;
        }

        public string Solder(int pin, int sector)
        {
            if (!BoardOut) return "Положите плату на верстак";
            if (pin < 0 || pin != DamagedPin) return "Здесь пайка не нужна";
            if (sector < 0 || sector >= 12) return "Ведите жало по кольцу";
            seams[ServiceBlock] |= 1 << sector;
            return null;
        }

        public string EndService()
        {
            if (ServiceSlot == Empty) return "Выберите блок на коврике";
            if (BoardOut) return "Сначала верните плату в корпус";
            if (LidOff) return "Сначала верните крышку блока";
            if (unlatched[0] || unlatched[1]) return "Закройте обе защёлки";
            ServiceSlot = Empty;
            return null;
        }

        public string ToggleBolt(int i)
        {
            if (ServiceSlot != Empty) return InService;
            if (Open) return "Сначала верните крышку на место";
            bolts[i] = !bolts[i];
            BoltCount += bolts[i] ? 1 : -1;
            return null;
        }

        public string ToggleCover()
        {
            if (ServiceSlot != Empty) return InService;
            if (!Open && BoltCount != 0) return "Выкрутите оставшиеся винты крышки";
            if (Open)
            {
                string reason = Connection(0) ?? Connection(1);
                if (reason != null) return reason;
            }
            Open = !Open;
            return null;
        }

        public string TogglePlug(int side)
        {
            if (ServiceSlot != Empty) return InService;
            if (!Open) return "Сначала снимите крышку";
            if (At(side) == Empty) return "Сначала вставьте блок в гнездо";
            plugs[side] = !plugs[side];
            return null;
        }

        public string CanLift(int slot)
        {
            if (ServiceSlot != Empty) return InService;
            if (slot < 0 || slot >= slots.Length || At(slot) == Empty) return "Выберите блок";
            if (slot < plugs.Length)
            {
                if (!Open) return "Сначала снимите крышку";
                if (Plugged(slot)) return "Отсоедините вилку над блоком";
            }
            return null;
        }

        public string CanPlace(int from, int to)
        {
            string reason = CanLift(from);
            if (reason != null) return reason;
            if (to < 0 || to >= slots.Length) return "Выберите гнездо или место на коврике";
            if (to < plugs.Length && !Open) return "Сначала снимите крышку";
            if (At(to) != Empty) return "Это место занято";
            return null;
        }

        public string Move(int from, int to)
        {
            string reason = CanPlace(from, to);
            if (reason != null) return reason;
            slots[to] = slots[from];
            slots[from] = Empty;
            return null;
        }

        string Connection(int side)
        {
            if (At(side) == Empty)
                return side == 0 ? "Вставьте блок левой руки" : "Вставьте блок правой руки";
            if (!Plugged(side))
                return side == 0 ? "Подключите вилку левой руки" : "Подключите вилку правой руки";
            return null;
        }

        // The isolated bench can pulse either connected arm with the lid in its tray.
        public string CanTest(int mask)
        {
            if (ServiceSlot != Empty) return InService;
            if (mask < 1 || mask > 3) return "Выберите руку для проверки";
            if (!Open && !Complete) return "Закрепите крышку или снимите её";
            if ((mask & 1) != 0 && Connection(0) is string reason) return reason;
            return (mask & 2) != 0 ? Connection(1) : null;
        }

        public Response Test(int side, bool high)
        {
            if (ServiceSlot != Empty || !Plugged(side) || seams[At(side)] != FullSeam) return Response.Silent;
            return shoulderFault && side == 0 && high ? Response.Cutout : Response.Ok;
        }
    }
}
