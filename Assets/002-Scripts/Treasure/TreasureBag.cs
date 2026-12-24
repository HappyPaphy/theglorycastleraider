using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The treasure the player is carrying this run: every piece with its tier and named item (Ruby, Golden Goblet...).
/// Sold for coins at a shop, each piece at its item's price.
/// Lives in the scene like the CoinWallet and PlayerUpgrades, so it is empty again when the run restarts:
/// treasure that wasn't sold before dying is lost, just like unspent coins.
/// Created on first use, no scene setup needed.
/// </summary>
public class TreasureBag : MonoBehaviour
{
    private static TreasureBag instance;

    /// <summary>The bag (made on first use).</summary>
    public static TreasureBag Instance
    {
        get
        {
            if (instance == null)
            {
                instance = FindAnyObjectByType<TreasureBag>();
                if (instance == null) { instance = new GameObject("TreasureBag").AddComponent<TreasureBag>(); }
            }
            return instance;
        }
    }

    /// <summary>Any count changed (picked up or sold).</summary>
    public static event Action Changed;
    /// <summary>A treasure was picked up (tier, item or null for a plain one, amount).</summary>
    public static event Action<TreasureTier, TreasureItem, int> Collected;

    /// <summary>
    /// Several carried pieces of the same item with the same gems set in them
    /// (or plain treasure of a tier when item is null).
    /// </summary>
    public struct Stack
    {
        public TreasureTier tier;
        public TreasureItem item;
        /// <summary>Gems set in each of these pieces (empty for most).</summary>
        public IReadOnlyList<TreasureItem> gems;
        /// <summary>The gem combo those gems make (null = none).</summary>
        public TreasureSettings.GemCombo combo;
        public int count;
        /// <summary>Coins for one.</summary>
        public int unitValue;
        /// <summary>One of the pieces in the stack (they are all alike).</summary>
        public Piece piece;

        public int Value => count * unitValue;
    }

    /// <summary>One piece of treasure being carried, with the gems set in it (if it has sockets).</summary>
    public class Piece
    {
        public readonly TreasureTier tier;
        public readonly TreasureItem item;
        internal readonly List<TreasureItem> setGems = new List<TreasureItem>();

        internal Piece(TreasureTier tier, TreasureItem item)
        {
            this.tier = tier;
            this.item = item;
        }

        public IReadOnlyList<TreasureItem> Gems => setGems;
        public int Sockets => item != null ? item.SocketCount : 0;
        public int FreeSockets => Mathf.Max(0, Sockets - setGems.Count);
        /// <summary>A loose gem (can be set into another piece).</summary>
        public bool IsGem => item != null && item.gem;
    }

    private readonly List<Piece> carried = new List<Piece>();
    private int soldTotal;

    private void Awake()
    {
        if (instance != null && instance != this) { Destroy(this); return; }
        instance = this;
    }

    private void OnDestroy()
    {
        if (instance == this) { instance = null; }
    }

    // =========================================================
    // READ (safe without creating the bag)
    // =========================================================

    public static int Count(TreasureTier tier)
    {
        if (instance == null) { return 0; }
        int n = 0;
        foreach (Piece p in instance.carried) { if (p.tier == tier) { n++; } }
        return n;
    }

    public static int Count(TreasureItem item)
    {
        if (instance == null || item == null) { return 0; }
        int n = 0;
        foreach (Piece p in instance.carried) { if (p.item == item) { n++; } }
        return n;
    }

    public static int TotalCount => instance != null ? instance.carried.Count : 0;

    private static readonly List<Piece> NoPieces = new List<Piece>();

    /// <summary>Every piece carried right now (don't change the list).</summary>
    public static IReadOnlyList<Piece> Pieces => instance != null ? instance.carried : NoPieces;

    /// <summary>The piece is still being carried (not sold, not set into another piece).</summary>
    public static bool Has(Piece piece) => instance != null && piece != null && instance.carried.Contains(piece);

    /// <summary>What the shop pays for one piece (its gems and combo included).</summary>
    public static int ValueOf(Piece piece)
    {
        TreasureSettings s = TreasureSettings.Load();
        return piece == null || s == null ? 0 : s.SellValue(piece.tier, piece.item, piece.Gems);
    }

    /// <summary>What the shop pays for every treasure of one tier carried right now.</summary>
    public static int Value(TreasureTier tier)
    {
        if (instance == null) { return 0; }
        int total = 0;
        foreach (Piece p in instance.carried) { if (p.tier == tier) { total += ValueOf(p); } }
        return total;
    }

    /// <summary>The kinds of loose gem carried, priciest first.</summary>
    public static List<TreasureItem> LooseGems()
    {
        var gems = new List<TreasureItem>();
        if (instance == null) { return gems; }
        foreach (Piece p in instance.carried) { if (p.IsGem && !gems.Contains(p.item)) { gems.Add(p.item); } }
        gems.Sort((a, b) => b.sellValue.CompareTo(a.sellValue));
        return gems;
    }

    /// <summary>Carried pieces with at least one empty gem socket.</summary>
    public static List<Piece> OpenSockets()
    {
        var pieces = new List<Piece>();
        if (instance == null) { return pieces; }
        foreach (Piece p in instance.carried) { if (p.FreeSockets > 0) { pieces.Add(p); } }
        return pieces;
    }

    /// <summary>What the shop pays for everything carried right now.</summary>
    public static int TotalValue => Value(TreasureTier.Regular) + Value(TreasureTier.Gold) + Value(TreasureTier.Rainbow);

    /// <summary>
    /// What is carried, grouped by item: the best tier first, then the priciest item first.
    /// Pass a tier to list only that tier.
    /// </summary>
    public static List<Stack> Stacks(TreasureTier? onlyTier = null)
    {
        var stacks = new List<Stack>();
        TreasureSettings s = TreasureSettings.Load();
        if (instance == null || s == null) { return stacks; }

        foreach (Piece p in instance.carried)
        {
            if (onlyTier.HasValue && p.tier != onlyTier.Value) { continue; }
            int i = stacks.FindIndex(st => st.item == p.item && st.tier == p.tier && SameGems(st.gems, p.Gems));
            if (i >= 0)
            {
                Stack st = stacks[i];
                st.count++;
                stacks[i] = st;
            }
            else
            {
                stacks.Add(new Stack
                {
                    tier = p.tier, item = p.item, count = 1, gems = new List<TreasureItem>(p.Gems),
                    combo = s.BestCombo(p.Gems), unitValue = ValueOf(p), piece = p
                });
            }
        }
        stacks.Sort((a, b) => a.tier != b.tier ? b.tier.CompareTo(a.tier) : b.unitValue.CompareTo(a.unitValue));
        return stacks;
    }

    /// <summary>Two pieces are alike: the same item and tier with the same gems set (in any order).</summary>
    public static bool SameKind(Piece a, Piece b) =>
        a != null && b != null && a.item == b.item && a.tier == b.tier && SameGems(a.Gems, b.Gems);

    // The same gems, in any order
    private static bool SameGems(IReadOnlyList<TreasureItem> a, IReadOnlyList<TreasureItem> b)
    {
        if ((a == null ? 0 : a.Count) != (b == null ? 0 : b.Count)) { return false; }
        if (a == null || a.Count == 0) { return true; }
        var left = new List<TreasureItem>(a);
        foreach (TreasureItem g in b) { if (!left.Remove(g)) { return false; } }
        return true;
    }

    /// <summary>Coins earned from selling treasure this run.</summary>
    public static int SoldTotal => instance != null ? instance.soldTotal : 0;

    // =========================================================
    // CHANGE
    // =========================================================

    /// <summary>Adds named treasure (its tier comes from the item).</summary>
    public static void Add(TreasureItem item, int amount = 1)
    {
        if (item == null) { return; }
        Put(item.tier, item, amount);
    }

    /// <summary>Adds treasure of a tier, each piece a random item of that tier (plain if the tier has none).</summary>
    public static void Add(TreasureTier tier, int amount = 1)
    {
        TreasureSettings s = TreasureSettings.Load();
        for (int i = 0; i < amount; i++) { Put(tier, s != null ? s.PickItem(tier) : null, 1); }
    }

    /// <summary>Adds treasure exactly as given (item may be null for a plain treasure of the tier).</summary>
    public static void Put(TreasureTier tier, TreasureItem item, int amount = 1)
    {
        if (amount <= 0) { return; }
        for (int i = 0; i < amount; i++) { Instance.carried.Add(new Piece(tier, item)); }
        TreasureHud.Ensure(); // the HUD counter appears with the first treasure
        Collected?.Invoke(tier, item, amount);
        Changed?.Invoke();
    }

    /// <summary>
    /// Sets one carried loose gem into a free socket of a carried piece (for good: it can't come back out).
    /// False if the piece has no free socket or no such loose gem is carried.
    /// </summary>
    public static bool SetGem(Piece piece, TreasureItem gem)
    {
        if (instance == null || piece == null || gem == null || !gem.gem) { return false; }
        if (piece.FreeSockets <= 0 || !instance.carried.Contains(piece)) { return false; }

        int loose = instance.carried.FindIndex(p => p.item == gem && p != piece);
        if (loose < 0) { return false; }

        instance.carried.RemoveAt(loose);
        piece.setGems.Add(gem);
        Changed?.Invoke();
        return true;
    }

    /// <summary>Sells every treasure of one tier. Returns the coins paid (0 = none carried).</summary>
    public static int SellTier(TreasureTier tier)
    {
        if (TreasureSettings.Load() == null || Count(tier) <= 0 || Wallet == null) { return 0; }

        int coins = Value(tier);
        instance.carried.RemoveAll(p => p.tier == tier);
        Pay(coins);
        Changed?.Invoke();
        return coins;
    }

    /// <summary>Sells everything carried. Returns the coins paid.</summary>
    public static int SellAll()
    {
        if (TreasureSettings.Load() == null || TotalCount <= 0 || Wallet == null) { return 0; }

        int coins = TotalValue;
        instance.carried.Clear();
        Pay(coins);
        Changed?.Invoke();
        return coins;
    }

    private static CoinWallet Wallet => PlayerController.instance != null ? PlayerController.instance.coinWallet : null;

    private static void Pay(int coins)
    {
        if (coins <= 0) { return; }
        instance.soldTotal += coins;
        Wallet.AddCoins(coins);
    }
}
