namespace ShopSphere.Data.Seed;

internal static class CatalogSeedData
{
    public sealed record CategorySeed(string Name, string Description);
    public sealed record ProductSeed(string Name, string Category, decimal Price, int Stock, string Description);

    public static readonly CategorySeed[] Categories =
    [
        new("Electronics", "Gadgets, audio and accessories for everyday tech."),
        new("Home & Kitchen", "Cookware, small appliances and home essentials."),
        new("Books", "Fiction, non-fiction and technical reading."),
        new("Sports & Outdoors", "Gear for training, hiking and the outdoors."),
        new("Fashion", "Clothing, bags and accessories.")
    ];

    public static readonly ProductSeed[] Products =
    [
        new("Wireless Noise-Cancelling Headphones", "Electronics", 199.99m, 25, "Over-ear headphones with active noise cancellation and 30-hour battery life."),
        new("Bluetooth Portable Speaker", "Electronics", 59.90m, 40, "Water-resistant speaker with deep bass and 12-hour playtime."),
        new("Mechanical Keyboard", "Electronics", 89.50m, 30, "Tenkeyless mechanical keyboard with hot-swappable switches and RGB lighting."),
        new("Ergonomic Wireless Mouse", "Electronics", 34.99m, 60, "Vertical design that reduces wrist strain, with silent clicks."),
        new("USB-C Docking Station", "Electronics", 129.00m, 15, "Dual-display dock with 100W power delivery and gigabit Ethernet."),
        new("4K Action Camera", "Electronics", 249.00m, 8, "Stabilized 4K60 recording, waterproof to 10 meters."),

        new("Cast Iron Skillet 12in", "Home & Kitchen", 39.95m, 35, "Pre-seasoned cast iron skillet for searing, baking and frying."),
        new("Pour-Over Coffee Set", "Home & Kitchen", 44.00m, 20, "Glass dripper, carafe and reusable stainless filter."),
        new("Chef's Knife 8in", "Home & Kitchen", 74.50m, 18, "High-carbon stainless steel blade with a full-tang handle."),
        new("Electric Kettle", "Home & Kitchen", 49.99m, 27, "1.7L kettle with temperature presets and keep-warm mode."),
        new("Bamboo Cutting Board Set", "Home & Kitchen", 24.99m, 50, "Three boards in different sizes with juice grooves."),
        new("Air Fryer 5L", "Home & Kitchen", 119.00m, 12, "Digital air fryer with eight presets and a dishwasher-safe basket."),

        new("Clean Architecture Explained", "Books", 32.00m, 45, "A practical guide to building maintainable, testable software."),
        new("SQL Performance Tuning", "Books", 41.50m, 22, "Indexes, execution plans and query patterns for relational databases."),
        new("The Pragmatic Builder", "Books", 29.99m, 33, "Timeless advice on craftsmanship for software developers."),
        new("Modern Web Apps with Angular", "Books", 38.00m, 19, "Standalone components, signals and reactive patterns in practice."),
        new("Distributed Systems Basics", "Books", 45.00m, 14, "Consistency, replication and messaging explained with examples."),
        new("The Mountain Novel", "Books", 16.99m, 60, "An award-winning story of an expedition into the unknown."),

        new("Yoga Mat Pro", "Sports & Outdoors", 45.00m, 40, "6mm non-slip mat with alignment lines and carry strap."),
        new("Adjustable Dumbbells Pair", "Sports & Outdoors", 179.00m, 10, "Quick-change dumbbells adjustable from 2.5 to 24 kg."),
        new("Trail Running Shoes", "Sports & Outdoors", 109.95m, 28, "Lightweight shoes with aggressive grip for rugged terrain."),
        new("Insulated Water Bottle", "Sports & Outdoors", 27.50m, 80, "Keeps drinks cold for 24 hours or hot for 12."),
        new("Two-Person Camping Tent", "Sports & Outdoors", 159.00m, 9, "Freestanding tent with rain fly, setup in under five minutes."),
        new("Resistance Bands Set", "Sports & Outdoors", 22.99m, 70, "Five bands with handles, ankle straps and door anchor."),

        new("Classic Denim Jacket", "Fashion", 79.00m, 24, "Timeless denim jacket with a relaxed fit."),
        new("Leather Everyday Backpack", "Fashion", 139.00m, 13, "Full-grain leather backpack with padded laptop sleeve."),
        new("Merino Wool Sweater", "Fashion", 89.00m, 21, "Soft, breathable merino knit for all seasons."),
        new("Canvas Sneakers", "Fashion", 54.99m, 37, "Low-top sneakers with cushioned insoles."),
        new("Polarized Sunglasses", "Fashion", 64.00m, 30, "UV400 polarized lenses with lightweight frames."),
        new("Minimalist Wrist Watch", "Fashion", 149.00m, 11, "Stainless steel case, sapphire glass and leather strap.")
    ];
}
