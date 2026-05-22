// ============================================================
//  🍔 Bot 2 — Fast Food Order Bot
//  NuGet: Telegram.Bot (v21+)
// ============================================================

using Telegram.Bot;
using Telegram.Bot.Polling;
using Telegram.Bot.Types;
using Telegram.Bot.Types.Enums;
using Telegram.Bot.Types.ReplyMarkups;

class FastFoodBot
{
    const string BOT_TOKEN = "8876109415:AAENgU8VebWukK4dSsICr8oQS1eRk0S9v0o";
    const long ADMIN_CHAT = -1001234567890;

    static ITelegramBotClient bot = new TelegramBotClient(BOT_TOKEN);

    static Dictionary<long, string> userState = new();
    static Dictionary<long, List<CartItem>> carts = new();
    static Dictionary<long, FoodOrderInfo> orders = new();

    // ─── Menyu ──────────────────────────────────────────────
    static readonly Dictionary<string, FoodItem> Menu = new()
    {
        ["burger"] = new("🍔 Cheese Burger", 45_000, 15, "https://via.placeholder.com/400x300?text=Burger"),
        ["pizza"] = new("🍕 Pizza", 65_000, 20, "https://via.placeholder.com/400x300?text=Pizza"),
        ["lavash"] = new("🌯 Lavash", 35_000, 10, "https://via.placeholder.com/400x300?text=Lavash"),
        ["cola"] = new("🥤 Cola", 15_000, 5, "https://via.placeholder.com/400x300?text=Cola"),
    };

    static async Task Main()
    {
        Console.WriteLine("🍔 FastFoodBot ishga tushdi...");

        var cts = new CancellationTokenSource();
        bot.StartReceiving(
            HandleUpdateAsync,
            HandleErrorAsync,
            new ReceiverOptions { AllowedUpdates = Array.Empty<UpdateType>() },
            cts.Token);

        Console.WriteLine("Botni to'xtatish uchun Enter bosing.");
        Console.ReadLine();
        cts.Cancel();
    }

    // ═══════════════════════════════════════════════════════
    static async Task HandleUpdateAsync(ITelegramBotClient bot, Update update, CancellationToken ct)
    {
        if (update.Type == UpdateType.Message && update.Message is { } msg)
            await OnMessage(msg, ct);
        else if (update.Type == UpdateType.CallbackQuery && update.CallbackQuery is { } cb)
            await OnCallback(cb, ct);
    }

    // ═══════════════════════════════════════════════════════
    static async Task OnMessage(Message msg, CancellationToken ct)
    {
        long chatId = msg.Chat.Id;

        // Lokatsiya yuborilgan bo'lsa
        if (msg.Location is { } loc)
        {
            await HandleLocation(chatId, loc, ct);
            return;
        }

        string text = msg.Text ?? "";

        // Holat bo'yicha qadamlarni bajarish
        if (userState.TryGetValue(chatId, out string? state))
        {
            await HandleOrderStep(chatId, text, state, ct);
            return;
        }

        switch (text)
        {
            case "/start":
                await SendMainMenu(chatId, ct);
                break;
            case "🍽 Menyu":
                await SendFoodMenu(chatId, ct);
                break;
            case "🛒 Savat":
                await ShowCart(chatId, ct);
                break;
            case "📞 Aloqa":
                await bot.SendMessage(chatId, "☎️ Operator: @fastfood_operator\n📱 +998 90 000 00 00",
                    cancellationToken: ct);
                break;
            default:
                await SendMainMenu(chatId, ct);
                break;
        }
    }

    // ─── Asosiy menyu ───────────────────────────────────────
    static async Task SendMainMenu(long chatId, CancellationToken ct)
    {
        var keyboard = new ReplyKeyboardMarkup(new[]
        {
            new[] { new KeyboardButton("🍽 Menyu"),  new KeyboardButton("🛒 Savat") },
            new[] { new KeyboardButton("📞 Aloqa") },
        })
        { ResizeKeyboard = true };

        await bot.SendMessage(chatId,
            "🍔 Fast Food botiga xush kelibsiz!\n\nTez va mazali buyurtma bering 😋",
            replyMarkup: keyboard, cancellationToken: ct);
    }

    // ─── Ovqat menyusi ──────────────────────────────────────
    static async Task SendFoodMenu(long chatId, CancellationToken ct)
    {
        var inline = new InlineKeyboardMarkup(new[]
        {
            new[] { InlineKeyboardButton.WithCallbackData("🍔 Burger",  "food_burger") },
            new[] { InlineKeyboardButton.WithCallbackData("🍕 Pizza",   "food_pizza")  },
            new[] { InlineKeyboardButton.WithCallbackData("🌯 Lavash",  "food_lavash") },
            new[] { InlineKeyboardButton.WithCallbackData("🥤 Cola",    "food_cola")   },
        });

        await bot.SendMessage(chatId, "🍽 Menyudan tanlang:", replyMarkup: inline, cancellationToken: ct);
    }

    // ─── Savat ──────────────────────────────────────────────
    static async Task ShowCart(long chatId, CancellationToken ct)
    {
        if (!carts.TryGetValue(chatId, out var cart) || cart.Count == 0)
        {
            await bot.SendMessage(chatId, "🛒 Savat bo'sh.", cancellationToken: ct);
            return;
        }

        var sb = new System.Text.StringBuilder("🛒 Sizning savatingiz:\n\n");
        int total = 0;
        foreach (var item in cart)
        {
            sb.AppendLine($"• {item.Name} x{item.Qty} — {item.TotalPrice:N0} so'm");
            total += item.TotalPrice;
        }
        sb.AppendLine($"\n💰 Jami: {total:N0} so'm");

        var inline = new InlineKeyboardMarkup(new[]
        {
            new[] { InlineKeyboardButton.WithCallbackData("✅ Buyurtma berish", "place_order") },
            new[] { InlineKeyboardButton.WithCallbackData("🗑 Tozalash",        "clear_cart")  },
        });

        await bot.SendMessage(chatId, sb.ToString(), replyMarkup: inline, cancellationToken: ct);
    }

    // ═══════════════════════════════════════════════════════
    //  CALLBACK HANDLER
    // ═══════════════════════════════════════════════════════
    static async Task OnCallback(CallbackQuery cb, CancellationToken ct)
    {
        long chatId = cb.Message!.Chat.Id;
        string data = cb.Data ?? "";

        await bot.AnswerCallbackQuery(cb.Id, cancellationToken: ct);

        if (data.StartsWith("food_"))
        {
            string key = data[5..];
            if (Menu.TryGetValue(key, out var item))
                await ShowFoodItem(chatId, key, item, ct);
            return;
        }

        if (data.StartsWith("add_"))
        {
            string key = data[4..];
            AddToCart(chatId, key);
            await bot.SendMessage(chatId, $"✅ {Menu[key].Name} savatga qo'shildi!", cancellationToken: ct);
            return;
        }

        switch (data)
        {
            case "place_order":
                orders[chatId] = new FoodOrderInfo { CartSnapshot = GetCartText(chatId), Total = GetCartTotal(chatId) };
                userState[chatId] = "waiting_name";
                await bot.SendMessage(chatId, "📝 Ismingizni kiriting:", cancellationToken: ct);
                break;

            case "clear_cart":
                carts[chatId] = new List<CartItem>();
                await bot.SendMessage(chatId, "🗑 Savat tozalandi.", cancellationToken: ct);
                break;

            case "back_menu":
                await SendFoodMenu(chatId, ct);
                break;
        }
    }

    // ─── Ovqat kartochkasi ──────────────────────────────────
    static async Task ShowFoodItem(long chatId, string key, FoodItem item, CancellationToken ct)
    {
        var inline = new InlineKeyboardMarkup(new[]
        {
            new[] { InlineKeyboardButton.WithCallbackData("➕ Savatga qo'shish", $"add_{key}") },
            new[] { InlineKeyboardButton.WithCallbackData("⬅️ Orqaga",           "back_menu")  },
        });

        string caption =
            $"{item.Name}\n\n" +
            $"💰 Narxi: {item.Price:N0} so'm\n" +
            $"🕒 {item.Minutes} daqiqada tayyor bo'ladi";

        try
        {
            await bot.SendPhoto(chatId, InputFile.FromUri(item.ImageUrl),
                caption: caption, replyMarkup: inline, cancellationToken: ct);
        }
        catch
        {
            await bot.SendMessage(chatId, caption, replyMarkup: inline, cancellationToken: ct);
        }
    }

    // ─── Savat yordamchilari ─────────────────────────────────
    static void AddToCart(long chatId, string key)
    {
        carts.TryAdd(chatId, new List<CartItem>());
        var existing = carts[chatId].FirstOrDefault(i => i.Key == key);
        if (existing != null) existing.Qty++;
        else carts[chatId].Add(new CartItem(key, Menu[key].Name, Menu[key].Price));
    }

    static string GetCartText(long chatId)
    {
        if (!carts.TryGetValue(chatId, out var cart)) return "—";
        return string.Join("\n", cart.Select(i => $"- {i.Name} x{i.Qty}"));
    }

    static int GetCartTotal(long chatId)
    {
        if (!carts.TryGetValue(chatId, out var cart)) return 0;
        return cart.Sum(i => i.TotalPrice);
    }

    // ═══════════════════════════════════════════════════════
    //  BUYURTMA QADAMLARI
    // ═══════════════════════════════════════════════════════
    static async Task HandleOrderStep(long chatId, string text, string state, CancellationToken ct)
    {
        switch (state)
        {
            case "waiting_name":
                orders[chatId].Name = text;
                userState[chatId] = "waiting_phone";
                await bot.SendMessage(chatId, "📞 Telefon raqam kiriting:", cancellationToken: ct);
                break;

            case "waiting_phone":
                orders[chatId].Phone = text;
                userState[chatId] = "waiting_location";

                var locButton = new ReplyKeyboardMarkup(
                    KeyboardButton.WithRequestLocation("📍 Lokatsiyamni yuborish"))
                { ResizeKeyboard = true, OneTimeKeyboard = true };

                await bot.SendMessage(chatId,
                    "📍 Yetkazib berish uchun lokatsiyangizni yuboring:",
                    replyMarkup: locButton, cancellationToken: ct);
                break;
        }
    }

    // ─── Lokatsiya qabul qilish ─────────────────────────────
    static async Task HandleLocation(long chatId, Location loc, CancellationToken ct)
    {
        if (!userState.TryGetValue(chatId, out string? state) || state != "waiting_location")
            return;

        userState.Remove(chatId);
        orders[chatId].Latitude = loc.Latitude;
        orders[chatId].Longitude = loc.Longitude;
        await FinishFoodOrder(chatId, ct);
    }

    // ─── Yakunlash ───────────────────────────────────────────
    static async Task FinishFoodOrder(long chatId, CancellationToken ct)
    {
        var o = orders[chatId];
        string orderText =
            $"🚚 *Yangi zakaz*\n\n" +
            $"👤 {o.Name}\n" +
            $"📞 {o.Phone}\n" +
            $"📍 Lokatsiya qabul qilindi\n\n" +
            $"🛒 Buyurtma:\n{o.CartSnapshot}\n\n" +
            $"💰 {o.Total:N0} so'm";

        await bot.SendMessage(chatId,
            "✅ Buyurtmangiz qabul qilindi!\n🕒 Taxminiy vaqt: 30-45 daqiqa",
            cancellationToken: ct);

        // Admin kanalga yuborish + lokatsiya
        try
        {
            await bot.SendMessage(ADMIN_CHAT, orderText,
                parseMode: ParseMode.Markdown, cancellationToken: ct);
            await bot.SendLocation(ADMIN_CHAT, o.Latitude, o.Longitude, cancellationToken: ct);
        }
        catch { }

        // Savatni tozalash
        carts[chatId] = new List<CartItem>();
        await SendMainMenu(chatId, ct);
    }

    static Task HandleErrorAsync(ITelegramBotClient bot, Exception ex, CancellationToken ct)
    {
        Console.WriteLine($"Xato: {ex.Message}");
        return Task.CompletedTask;
    }
}

// ─── Model klasslar ─────────────────────────────────────────
record FoodItem(string Name, int Price, int Minutes, string ImageUrl);

class CartItem
{
    public string Key { get; }
    public string Name { get; }
    public int Price { get; }
    public int Qty { get; set; } = 1;
    public int TotalPrice => Price * Qty;
    public CartItem(string key, string name, int price) { Key = key; Name = name; Price = price; }
}

class FoodOrderInfo
{
    public string Name { get; set; } = "";
    public string Phone { get; set; } = "";
    public double Latitude { get; set; }
    public double Longitude { get; set; }
    public string CartSnapshot { get; set; } = "";
    public int Total { get; set; }
}