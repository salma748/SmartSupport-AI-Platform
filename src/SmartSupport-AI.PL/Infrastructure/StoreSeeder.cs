using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using SmartSupport_AI.BLL.Constants;
using SmartSupport_AI.BLL.Services.Classes.Store;
using SmartSupport_AI.DAL.Contexts;
using SmartSupport_AI.DAL.Entites;

namespace SmartSupport_AI.PL.Infrastructure
{
    /// <summary>
    /// Fills the shop with Egyptian data so it looks alive on the first run:
    ///   1. the catalog (8 categories, 64 antiques / frames / lamps ...)           - always, when the shop is empty
    ///   2. ~120 Egyptian customers and ~300 orders in every status with tracking   - only with Seed:DemoData = true
    ///      and Seed:DemoCustomerPassword set (all demo customers use that password)
    ///   3. store help articles and policies for the AI assistant                   - with Seed:DemoData = true
    /// Existing rows are never deleted. The only thing refreshed on every start is the picture path of a product
    /// (see RefreshProductImagesAsync), so dropping a real photo into wwwroot/img/products is enough.
    /// </summary>
    public static class StoreSeeder
    {
        public static async Task SeedAsync(IServiceProvider services, IConfiguration configuration)
        {
            var logger = services.GetRequiredService<ILoggerFactory>().CreateLogger("StoreSeeder");
            var db = services.GetRequiredService<SmartSupportDbContext>();
            var userManager = services.GetRequiredService<UserManager<User>>();

            await SeedCatalogAsync(db, logger);
            await RefreshProductImagesAsync(db, services.GetRequiredService<IWebHostEnvironment>(), logger);
            await BackfillTrackingAsync(db);

            if (!configuration.GetValue<bool>("Seed:DemoData")) return;

            await SeedKnowledgeAsync(db, logger);
            await SeedCustomersAndOrdersAsync(db, userManager, configuration, logger);
        }

        // ------------------------------------------------------------------ 1. Catalog

        private record Cat(string Slug, string Name, string Description);
        // slug, name, description, material, origin, price, stock, featured
        private record Prod(string Slug, string Name, string Description, string Material, string Origin, decimal Price, int Stock, bool Featured = false);

        private static readonly Cat[] Categories =
        {
            new("frames", "براويز خشب", "براويز خشب منحوتة يدوياً بأيدي صنايعية مصريين، لصورك ولوحاتك."),
            new("brass", "نحاسيات", "دلات وصواني وأباريق من النحاس الأصلي بنقوش شرقية قديمة."),
            new("lamps", "فوانيس وأباجورات", "فوانيس نحاس بزجاج ملوّن تنوّر البيت بروح رمضان طول السنة."),
            new("ceramics", "خزف وفخار", "مزهريات وأواني من الفخار والخزف المصري المرسوم يدوياً."),
            new("clocks", "ساعات حائط", "ساعات حائط كلاسيكية بإطارات خشب ونحاس."),
            new("mirrors", "مرايا", "مرايا بإطارات منحوتة ومذهبة تضيف دفء وفخامة لأي ركن."),
            new("boxes", "صناديق وعلب خشب", "صناديق خشب مطعّمة بالصدف والعاج الصناعي على الطريقة الشامية والمصرية."),
            new("decor", "تحف وديكور", "تحف فرعونية وقطع ديكور مستوحاة من حضارة مصر القديمة.")
        };

        private static readonly Prod[] Products =
        {
            // --- براويز خشب
            new("frames", "برواز خشب جوز منحوت يدوياً 30×40", "برواز من خشب الجوز الأصلي بحفر يدوي دقيق على الأطراف، مناسب للصور العائلية واللوحات الصغيرة.", "خشب جوز", "خان الخليلي، القاهرة", 680, 14, true),
            new("frames", "برواز بلوط كلاسيك مقاس A4", "إطار بلوط بسيط وأنيق بزجاج شفاف وظهر خشبي قوي، يتعلّق أو يقف على المكتب.", "خشب بلوط", "الفيوم", 420, 25),
            new("frames", "برواز ماهوجني بنقوش إسلامية", "برواز ماهوجني غامق بنقوش هندسية إسلامية محفورة باليد، قطعة تليق بالصالون.", "خشب ماهوجني", "الحسين، القاهرة", 950, 9),
            new("frames", "برواز مذهّب بطراز ملكي", "إطار مزخرف بماء الذهب على الطراز الملكي القديم، مثالي للوحات الزيتية الكبيرة.", "خشب زان مذهّب", "دمياط", 1850, 5),
            new("frames", "برواز أسود مودرن 50×70", "برواز أسود مطفي بخطوط مستقيمة، يناسب البوسترات واللوحات العصرية.", "خشب موسكي", "القاهرة", 520, 30),
            new("frames", "برواز زيتوني بإطار عريض", "إطار عريض بلون زيتوني دافئ مع لمسة قديمة، يبرز الصور بالأبيض والأسود.", "خشب زان", "الإسكندرية", 740, 12),
            new("frames", "برواز أبيض رستيك قديم", "برواز مصبوغ بالأبيض ومعالج ليبدو قديماً بخدوش خفيفة، ستايل شبه شيك.", "خشب معالج", "المنصورة", 560, 0),
            new("frames", "برواز أحمر طوبي بنقوش فرعونية", "برواز بلون الطوب الأحمر بنقوش حورس وزهرة اللوتس على الأطراف.", "خشب أرو", "الأقصر", 1150, 7),

            // --- نحاسيات
            new("brass", "دلة قهوة نحاس أصفر عربية", "دلة قهوة بحلق طويل ومقبض متين، نحاس أصفر لامع بنقوش يدوية على البدن.", "نحاس أصفر", "خان الخليلي، القاهرة", 1450, 10, true),
            new("brass", "صينية نحاس منقوشة مع دلة", "طقم صينية دائرية منقوشة بدلة نحاس أحمر، يكمّل ركن الضيافة في أي بيت.", "نحاس أحمر", "الحسين، القاهرة", 2300, 6),
            new("brass", "إبريق شاي فضي قديم", "إبريق شاي مطلي بالفضة على الطراز القديم مع صينية تقديم، قطعة من الأربعينيات.", "نيكل مفضّض", "الإسكندرية", 1750, 3),
            new("brass", "دلة نحاس بباتينا خضراء", "دلة نحاس بلمسة أكسدة خضراء تعطيها شكل الأنتيك الأصلي.", "نحاس مؤكسد", "الغورية، القاهرة", 1980, 8),
            new("brass", "طقم قهوة نحاس ذهبي", "طقم كامل من الدلة والصينية بتشطيب ذهبي لامع، يصلح هدية فاخرة.", "نحاس مطلي ذهب", "خان الخليلي، القاهرة", 2650, 4),
            new("brass", "إبريق نحاس أحمر محفور", "إبريق من النحاس الأحمر بحفر يدوي على الرقبة والبطن، يتحمل الاستخدام والعرض.", "نحاس أحمر", "طنطا", 1380, 11),
            new("brass", "طقم صينية فضية صغيرة", "صينية صغيرة مع إبريق بتشطيب فضي هادي مناسب لركن الشاي.", "نحاس مفضّض", "القاهرة", 1600, 9),
            new("brass", "دلة قهوة مصرية قديمة", "دلة أنتيك أصلية من أوائل القرن العشرين، عليها آثار الزمن التي تزيد من قيمتها.", "نحاس أصفر قديم", "سوق الجمعة، القاهرة", 3200, 2),

            // --- فوانيس وأباجورات
            new("lamps", "فانوس مصري نحاس بزجاج أحمر", "فانوس نحاس كلاسيكي بزجاج أحمر ملوّن يعطي إضاءة دافئة، يعمل بلمبة LED.", "نحاس وزجاج ملوّن", "الغورية، القاهرة", 540, 40, true),
            new("lamps", "فانوس نحاس بزجاج أزرق", "نفس صنعة الفانوس المصري الأصيل بزجاج أزرق سماوي هادئ.", "نحاس وزجاج ملوّن", "الغورية، القاهرة", 540, 22),
            new("lamps", "فانوس نحاس بزجاج أخضر", "فانوس زجاج أخضر زمردي بإضاءة ناعمة، يناسب الشرفات والمداخل.", "نحاس وزجاج ملوّن", "الغورية، القاهرة", 560, 18),
            new("lamps", "فانوس بنفسجي مزخرف", "فانوس بزجاج بنفسجي وزخارف مفرغة، قطعة مختلفة لعشاق الألوان الغريبة.", "نحاس وزجاج ملوّن", "الجمالية، القاهرة", 620, 15),
            new("lamps", "فانوس عنبري كبير", "فانوس كبير الحجم بزجاج عنبري ذهبي، يصلح أرضية للصالات الواسعة.", "نحاس وزجاج ملوّن", "الجمالية، القاهرة", 1250, 8),
            new("lamps", "فانوس وردي هادئ", "فانوس بزجاج وردي فاتح يعطي إضاءة رومانسية لغرف النوم.", "نحاس وزجاج ملوّن", "طنطا", 590, 20),
            new("lamps", "فانوس تركواز مفرغ", "فانوس تركواز بنقوش مفرغة تنعكس ظلالها على الحيطة بشكل جميل.", "نحاس وزجاج ملوّن", "الغورية، القاهرة", 680, 13),
            new("lamps", "فانوس كلاسيك ذهبي", "فانوس بتشطيب ذهبي وزجاج شفاف، أنيق ومناسب لأي ديكور.", "نحاس مطلي ذهب", "خان الخليلي، القاهرة", 780, 0),

            // --- خزف وفخار
            new("ceramics", "مزهرية فخار أزرق فيومي", "مزهرية فخار مرسومة يدوياً بالأزرق الفيومي المميز، بحلق ضيق للورد الطويل.", "فخار مزجّج", "تونس، الفيوم", 480, 24, true),
            new("ceramics", "مزهرية تراكوتا بنقوش", "مزهرية بلون الطين الأحمر الطبيعي ونقوش بسيطة محفورة قبل الحرق.", "فخار تراكوتا", "قنا", 390, 30),
            new("ceramics", "مزهرية كريمي أنتيك", "مزهرية بلون العاج مع خطوط رفيعة وتأثير شروخ قديم، تناسب ستايل الشبشي شيك.", "خزف", "الإسكندرية", 650, 10),
            new("ceramics", "مزهرية أخضر زمردي", "قطعة خزف بلون أخضر عميق ولمعة زجاجية، تضيف ألواناً لأي رف.", "خزف مزجّج", "الفسطاط، القاهرة", 720, 9),
            new("ceramics", "إبريق فخار قناوي", "إبريق فخار تقليدي من قنا مرسوم بخطوط بنية، لتبريد المياه أو للعرض.", "فخار قناوي", "قنا", 340, 35),
            new("ceramics", "مزهرية كحلي مذهّبة الحواف", "مزهرية بلون كحلي ملكي مع حواف مذهبة بطريقة الحرق الثانية.", "خزف", "القاهرة", 890, 7),
            new("ceramics", "مزهرية ذهبية صغيرة", "مزهرية صغيرة بتشطيب ذهبي مطفي مناسبة للطاولات الجانبية.", "خزف", "الإسكندرية", 360, 28),
            new("ceramics", "مزهرية بوردو بقاعدة عريضة", "مزهرية بلون بوردو غامق وقاعدة عريضة ثابتة، تتحمل باقات الورد الكبيرة.", "فخار مزجّج", "الفيوم", 520, 16),

            // --- ساعات حائط
            new("clocks", "ساعة حائط خشب جوز", "ساعة بإطار جوز غامق وأرقام واضحة، دقيقة وهادئة بدون صوت تكتكة.", "خشب جوز", "دمياط", 760, 18, true),
            new("clocks", "ساعة نحاس ذهبية كلاسيك", "ساعة بإطار نحاس ذهبي وميناء كريمي، بحركة كوارتز يابانية.", "نحاس", "خان الخليلي، القاهرة", 1150, 12),
            new("clocks", "ساعة سوداء بعقارب كلاسيك", "ساعة سوداء بأرقام فاتحة، تضيف لمسة جادة لمكاتب العمل.", "خشب موسكي", "القاهرة", 690, 20),
            new("clocks", "ساعة بنية فاتحة رومانية", "ساعة بإطار بني دافئ ومينا بأرقام رومانية مرسومة.", "خشب زان", "المنصورة", 840, 14),
            new("clocks", "ساعة أحمر قديم بتأثير عتيق", "ساعة بإطار أحمر مطفي بتأثير عتيق، تعطي إحساس البيوت القديمة.", "خشب معالج", "الإسكندرية", 920, 8),
            new("clocks", "ساعة فضية بميناء أبيض", "ساعة بتشطيب فضي ناعم وميناء أبيض ناصع، مناسبة للمطابخ والصالات.", "معدن مطلي", "القاهرة", 580, 26),
            new("clocks", "ساعة بنية بأرقام رومانية", "ساعة بنية غامقة بميناء بيج وأرقام رومانية، من الإنتاج المحدود.", "خشب موسكي", "دمياط", 1050, 5),
            new("clocks", "ساعة ذهبية فاتحة كبيرة", "ساعة بقطر كبير بإطار ذهبي فاتح، تصلح لجدار الصالون الواسع.", "نحاس مطلي", "خان الخليلي، القاهرة", 1680, 6),

            // --- مرايا
            new("mirrors", "مرآة مقوسة بإطار مذهّب", "مرآة بقمة مقوسة وإطار مذهب محفور، مناسبة للمداخل والممرات.", "خشب مذهّب", "دمياط", 2100, 6, true),
            new("mirrors", "مرآة بيضاوية خشب جوز", "مرآة بيضاوية بإطار جوز غامق، تعلق رأسياً أو أفقياً.", "خشب جوز", "القاهرة", 1450, 10),
            new("mirrors", "مرآة مقوسة إطار ذهبي فاتح", "مرآة بإطار رفيع بلون ذهبي فاتح وزجاج مشطوف الحواف.", "خشب وألومنيوم", "الإسكندرية", 1650, 8),
            new("mirrors", "مرآة بيضاوية سوداء", "مرآة بإطار أسود مطفي، ستايل عصري بسيط.", "خشب موسكي", "القاهرة", 980, 15),
            new("mirrors", "مرآة مقوسة إطار خشب طبيعي", "إطار خشب طبيعي بدون صبغة يظهر عروق الخشب، مرآة دافئة وبسيطة.", "خشب زان", "الفيوم", 1250, 11),
            new("mirrors", "مرآة بيضاوية نحاسية", "إطار نحاسي بلون الكوبري المحمر مع حفر خفيف، لإطلالة قديمة.", "نحاس أحمر", "خان الخليلي، القاهرة", 1890, 5),
            new("mirrors", "مرآة صغيرة بإطار عاجي", "مرآة صغيرة بإطار بلون العاج، لطاولات الزينة والحمامات.", "خشب معالج", "المنصورة", 540, 22),
            new("mirrors", "مرآة بيضاوية بوردو", "مرآة بإطار بوردو عميق ولمسات ذهبية رفيعة، قطعة مميزة لغرف النوم.", "خشب أرو", "الحسين، القاهرة", 1380, 0),

            // --- صناديق وعلب خشب
            new("boxes", "صندوق خشب مطعّم بالصدف", "صندوق مجوهرات من خشب الجوز بتطعيم صدف وعاج صناعي على الطريقة الشامية.", "خشب جوز وصدف", "خان الخليلي، القاهرة", 890, 16, true),
            new("boxes", "صندوق بُنّي أحمر مطعّم", "علبة بلون بني محمر وتطعيم هندسي، تسع الساعات والإكسسوارات.", "خشب أرو", "الحسين، القاهرة", 760, 14),
            new("boxes", "صندوق أبنوس مطعّم", "صندوق أسود لامع بتطعيم أبيض ناصع، يتباهى بالتناقض الجميل.", "خشب أبنوس", "الأقصر", 1250, 7),
            new("boxes", "صندوق كنز خشب طبيعي", "صندوق بشكل صندوق الكنوز القديم بقفل نحاسي صغير.", "خشب زان", "دمياط", 680, 21),
            new("boxes", "علبة مجوهرات بُنّي غامق", "علبة بدرجات البني الغامق وبطانة قطيفة، بها حجرات صغيرة منظمة.", "خشب موسكي", "القاهرة", 520, 27),
            new("boxes", "صندوق ريفي بخطوط بسيطة", "صندوق ريفي يصلح لتخزين الأغراض الصغيرة أو كطاولة جانبية صغيرة.", "خشب معالج", "الفيوم", 450, 19),
            new("boxes", "صندوق بني بتطعيم عاج", "صندوق بني بتطعيم عاجي دقيق، من أعمال الحرفيين بالحسين.", "خشب جوز", "الحسين، القاهرة", 980, 9),
            new("boxes", "علبة هدايا خشب فاتح", "علبة خشب فاتحة اللون بتطعيم ناعم، مناسبة لتغليف الهدايا الغالية.", "خشب زان", "المنصورة", 410, 32),

            // --- تحف وديكور
            new("decor", "قناع فرعوني ذهبي", "قناع حائط على طراز توت عنخ آمون بألوان الذهبي والأزرق اللازوردي.", "راتنج وطلاء ذهبي", "الأقصر", 1350, 12, true),
            new("decor", "قناع فرعوني بدرجات الرمل", "قناع بلون الحجر الرملي ونقوش خفيفة، مناسب لديكور هادئ.", "جبس", "أسوان", 990, 15),
            new("decor", "قناع فرعوني فيروزي", "قناع بلون فيروزي وإكليل ذهبي، من الأعمال اليدوية بالأقصر.", "راتنج", "الأقصر", 1180, 8),
            new("decor", "تمثال فرعوني بلون العاج", "تمثال على هيئة رأس ملكي بلون العاج وقاعدة خشبية.", "جبس", "أسوان", 850, 10),
            new("decor", "قناع برونزي قديم", "قناع بتشطيب برونزي مؤكسد، يعطي ملمس معدن قديم أصلي.", "راتنج برونزي", "القاهرة", 1480, 6),
            new("decor", "قناع أحمر وذهبي", "قناع بألوان الأحمر والذهبي، مستوحى من تيجان ملوك الأسرات.", "راتنج", "الأقصر", 1250, 7),
            new("decor", "تمثال رخامي أخضر باهت", "تمثال بلون أخضر باهت كالحجر الجيري المصقول، يناسب المكاتب.", "حجر صناعي", "أسوان", 790, 13),
            new("decor", "قناع أزرق لازوردي", "قناع باللون الأزرق الملكي وحواف ذهبية، قطعة مميزة للمجموعات.", "راتنج", "القاهرة", 1620, 4)
        };

        private static async Task SeedCatalogAsync(SmartSupportDbContext db, ILogger logger)
        {
            if (await db.ProductCategories.AnyAsync()) return;

            var cats = Categories.Select(c => new ProductCategory { Slug = c.Slug, Name = c.Name, Description = c.Description }).ToList();
            db.ProductCategories.AddRange(cats);
            await db.SaveChangesAsync();

            var rng = new Random(77);
            var counters = new Dictionary<string, int>();
            foreach (var p in Products)
            {
                counters[p.Slug] = counters.GetValueOrDefault(p.Slug) + 1;   // picture number 1..8 inside the category

                db.Products.Add(new Product
                {
                    ProductCategoryId = cats.First(c => c.Slug == p.Slug).ProductCategoryId,
                    Name = p.Name,
                    Description = p.Description,
                    Material = p.Material,
                    Origin = p.Origin,
                    Price = p.Price,
                    Stock = p.Stock,
                    ImageUrl = $"/img/products/{p.Slug}-{counters[p.Slug]}.svg",
                    IsFeatured = p.Featured,
                    IsActive = true,
                    CreatedAt = DateTime.UtcNow.AddDays(-rng.Next(1, 150))
                });
            }

            await db.SaveChangesAsync();
            logger.LogInformation("Seeded the shop catalog: {Categories} categories, {Products} products.", cats.Count, Products.Length);
        }

        // A real photo beats the drawn illustration: if wwwroot/img/products/<category>-<number>.jpg (or .jpeg/.png/.webp)
        // exists, the product uses it, otherwise it keeps the .svg illustration. Pictures uploaded from the back office
        // (/img/products/uploads/...) are never replaced. Runs on every start, so no database reset is needed.
        private static async Task RefreshProductImagesAsync(SmartSupportDbContext db, IWebHostEnvironment env, ILogger logger)
        {
            var folder = Path.Combine(env.WebRootPath ?? Path.Combine(env.ContentRootPath, "wwwroot"), "img", "products");
            if (!Directory.Exists(folder)) return;

            var products = await db.Products.Include(p => p.Category).OrderBy(p => p.ProductId).ToListAsync();
            var counters = new Dictionary<string, int>();
            var changed = 0;

            foreach (var product in products)
            {
                var slug = product.Category.Slug;
                counters[slug] = counters.GetValueOrDefault(slug) + 1;
                if (product.ImageUrl.StartsWith("/img/products/uploads/", StringComparison.OrdinalIgnoreCase)) continue;

                var baseName = $"{slug}-{counters[slug]}";
                var ext = new[] { ".jpg", ".jpeg", ".png", ".webp" }.FirstOrDefault(e => File.Exists(Path.Combine(folder, baseName + e))) ?? ".svg";
                var url = $"/img/products/{baseName}{ext}";

                if (product.ImageUrl != url)
                {
                    product.ImageUrl = url;
                    changed++;
                }
            }

            if (changed > 0)
            {
                await db.SaveChangesAsync();
                logger.LogInformation("Updated the picture of {Count} product(s).", changed);
            }
        }

        // Orders created before the shop existed (SS-1001...) get a simple tracking history so their page is not empty.
        private static async Task BackfillTrackingAsync(SmartSupportDbContext db)
        {
            var orders = await db.Orders.Where(o => !o.TrackingEvents.Any()).ToListAsync();
            foreach (var order in orders)
            {
                AddJourney(order, new Random(order.OrderId));
            }
            if (orders.Count > 0) await db.SaveChangesAsync();
        }

        // ------------------------------------------------------------------ 2. Customers + orders

        private static readonly (string Ar, string En)[] MaleNames =
        {
            ("محمد","mohamed"),("أحمد","ahmed"),("محمود","mahmoud"),("مصطفى","mostafa"),("علي","ali"),("حسن","hassan"),
            ("إبراهيم","ibrahim"),("عمر","omar"),("خالد","khaled"),("يوسف","youssef"),("كريم","karim"),("طارق","tarek"),
            ("هاني","hany"),("وائل","wael"),("سامح","sameh"),("أيمن","ayman"),("شريف","sherif"),("عمرو","amr"),
            ("ماجد","maged"),("ياسر","yasser")
        };

        private static readonly (string Ar, string En)[] FemaleNames =
        {
            ("فاطمة","fatma"),("مريم","mariam"),("نورا","noura"),("سارة","sara"),("هبة","heba"),("أميرة","amira"),
            ("منى","mona"),("دعاء","doaa"),("رانيا","rania"),("ياسمين","yasmin"),("هند","hend"),("آية","aya"),
            ("سلمى","salma"),("مي","mai"),("نهى","noha"),("داليا","dalia"),("إيمان","eman"),("شيماء","shaimaa"),
            ("رحاب","rehab"),("ندى","nada")
        };

        private static readonly (string Ar, string En)[] LastNames =
        {
            ("عبد الرحمن","abdelrahman"),("السيد","elsayed"),("حسين","hussein"),("فتحي","fathy"),("الشافعي","elshafei"),
            ("عثمان","osman"),("منصور","mansour"),("الجمل","elgamal"),("عبد العزيز","abdelaziz"),("سليمان","soliman"),
            ("رمضان","ramadan"),("زكي","zaki"),("الدسوقي","eldesouky"),("البنا","elbanna"),("شحاتة","shehata"),
            ("عوض","awad"),("النجار","elnagar"),("الحداد","elhaddad"),("قاسم","kassem"),("عيسى","eissa"),
            ("فرج","farag"),("بدر","badr"),("جاد","gad"),("صبري","sabry"),("مرسي","morsy")
        };

        private static readonly string[] Streets =
        {
            "شارع التحرير","شارع الجمهورية","شارع النيل","شارع 26 يوليو","شارع الهرم","شارع فيصل","شارع جامعة الدول العربية",
            "شارع الثورة","شارع الجيش","شارع البحر","شارع بورسعيد","شارع سعد زغلول","شارع مصطفى كامل","شارع عباس العقاد",
            "شارع الحجاز","شارع النصر","شارع الخليفة المأمون","شارع التسعين","شارع ٩ بالمعادي","شارع أحمد عرابي"
        };

        private static readonly (string Status, int Weight)[] StatusWeights =
        {
            (OrderStatuses.Delivered, 45), (OrderStatuses.Shipped, 12), (OrderStatuses.OutForDelivery, 8),
            (OrderStatuses.Processing, 12), (OrderStatuses.Pending, 12), (OrderStatuses.Cancelled, 11)
        };

        private static async Task SeedCustomersAndOrdersAsync(SmartSupportDbContext db, UserManager<User> userManager,
            IConfiguration configuration, ILogger logger)
        {
            if (await db.Orders.AnyAsync(o => o.OrderNumber.StartsWith("BA-"))) return;

            var password = configuration["Seed:DemoCustomerPassword"];
            if (string.IsNullOrWhiteSpace(password))
            {
                logger.LogWarning("Seed:DemoCustomerPassword is not set, so the demo customers and orders were skipped.");
                return;
            }

            var products = await db.Products.AsNoTracking().ToListAsync();
            if (products.Count == 0) return;

            var rng = new Random(2026);
            var customers = new List<Customer>();

            // 1. ~120 Egyptian customers (one password hash is reused so seeding stays fast).
            var hash = userManager.PasswordHasher.HashPassword(new User(), password);
            for (var i = 0; i < 120; i++)
            {
                var male = i % 2 == 0;
                var first = (male ? MaleNames : FemaleNames)[rng.Next(20)];
                var last = LastNames[rng.Next(LastNames.Length)];
                var email = $"{first.En}.{last.En}{i + 1}@example.com";

                var user = new User
                {
                    FullName = $"{first.Ar} {last.Ar}",
                    UserName = email,
                    Email = email,
                    EmailConfirmed = true,
                    PhoneNumber = RandomPhone(rng),
                    Status = "Active",
                    CreatedAt = DateTime.UtcNow.AddDays(-rng.Next(5, 200)),
                    PasswordHash = hash,
                    SecurityStamp = Guid.NewGuid().ToString()
                };

                var created = await userManager.CreateAsync(user);
                if (!created.Succeeded) continue;
                await userManager.AddToRoleAsync(user, AppRoles.Customer);

                var customer = new Customer { UserId = user.Id, PreferredLanguage = "Arabic", RegisteredAt = user.CreatedAt, User = user };
                db.Customers.Add(customer);
                customers.Add(customer);
            }
            await db.SaveChangesAsync();

            // 2. The demo customer from the user-secrets (if any) gets one order in every status.
            var demoEmail = configuration["Seed:DemoCustomerEmail"];
            var demo = string.IsNullOrWhiteSpace(demoEmail)
                ? null
                : await db.Customers.Include(c => c.User).FirstOrDefaultAsync(c => c.User.Email == demoEmail);

            var number = 100000;
            var orders = new List<Order>();

            if (demo != null)
            {
                var plan = new[]
                {
                    OrderStatuses.Pending, OrderStatuses.Processing, OrderStatuses.Shipped,
                    OrderStatuses.OutForDelivery, OrderStatuses.Delivered, OrderStatuses.Delivered, OrderStatuses.Cancelled
                };
                foreach (var status in plan)
                    orders.Add(BuildOrder(++number, demo, status, products, rng, demo.User.FullName));
            }

            // 3. ~300 orders for the other customers.
            for (var i = 0; i < 300; i++)
            {
                var customer = customers[rng.Next(customers.Count)];
                orders.Add(BuildOrder(++number, customer, PickStatus(rng), products, rng, customer.User.FullName));
            }

            db.Orders.AddRange(orders);
            await db.SaveChangesAsync();
            logger.LogInformation("Seeded {Customers} Egyptian customers and {Orders} orders with tracking history.", customers.Count, orders.Count);
        }

        private static Order BuildOrder(int number, Customer customer, string status, List<Product> products, Random rng, string fullName)
        {
            var governorate = PickGovernorate(rng);
            var city = EgyptData.Cities[governorate][rng.Next(EgyptData.Cities[governorate].Length)];

            // Age of the order depends on its status, so a "Pending" order is always recent.
            var ageDays = status switch
            {
                OrderStatuses.Pending => rng.NextDouble() * 1.0,
                OrderStatuses.Processing => 0.5 + rng.NextDouble() * 1.5,
                OrderStatuses.Shipped => 2 + rng.NextDouble() * 2,
                OrderStatuses.OutForDelivery => 3 + rng.NextDouble() * 3,
                OrderStatuses.Delivered => 7 + rng.NextDouble() * 100,
                _ => 3 + rng.NextDouble() * 60
            };

            var items = new List<OrderItem>();
            foreach (var product in products.OrderBy(_ => rng.Next()).Take(rng.Next(1, 4)))
            {
                items.Add(new OrderItem { ProductId = product.ProductId, ProductName = product.Name, UnitPrice = product.Price, Quantity = rng.Next(1, 3) });
            }

            var subtotal = items.Sum(i => i.UnitPrice * i.Quantity);
            var fee = (governorate is "القاهرة" or "الجيزة") ? 40m : (governorate == "الإسكندرية" ? 55m : 70m);
            if (subtotal >= 3000m) fee = 0m;

            var placed = DateTime.UtcNow.AddDays(-ageDays);
            var order = new Order
            {
                CustomerId = customer.CustomerId,
                OrderNumber = $"BA-{number}",
                OrderStatus = status,
                PlacedAt = placed,
                TotalAmount = subtotal + fee,
                ShippingFee = fee,
                PaymentMethod = StoreService.CashOnDelivery,
                ShippingName = fullName,
                ShippingPhone = customer.User.PhoneNumber ?? RandomPhone(rng),
                Governorate = governorate,
                City = city,
                ShippingAddress = $"{rng.Next(1, 90)} {Streets[rng.Next(Streets.Length)]}، {city}، الدور {rng.Next(1, 9)}، شقة {rng.Next(1, 40)}",
                EstimatedDelivery = placed.AddDays((governorate is "القاهرة" or "الجيزة") ? 2 : (governorate == "الإسكندرية" ? 3 : 5)),
                Items = items
            };

            AddJourney(order, rng);
            return order;
        }

        // Builds the tracking events an order of this status would really have, spread over time.
        private static void AddJourney(Order order, Random rng)
        {
            var t = order.PlacedAt;
            void Add(string status, DateTime when, string? location = null, string? title = null)
            {
                var ev = StoreService.BuildTrackingEvent(order, status, when, location);
                if (title != null) ev.Title = title;
                order.TrackingEvents.Add(ev);
            }

            Add(OrderStatuses.Pending, t);

            if (order.OrderStatus == OrderStatuses.Cancelled)
            {
                Add(OrderStatuses.Cancelled, t.AddHours(rng.Next(1, 20)));
                return;
            }
            if (order.OrderStatus == OrderStatuses.Pending) return;

            Add(OrderStatuses.Processing, t.AddHours(rng.Next(2, 10)));
            if (order.OrderStatus == OrderStatuses.Processing) return;

            Add(OrderStatuses.Shipped, t.AddDays(1).AddHours(rng.Next(0, 6)));
            var hub = string.IsNullOrEmpty(order.Governorate) ? "المحافظة" : order.Governorate;
            Add(OrderStatuses.Shipped, t.AddDays(1.8).AddHours(rng.Next(0, 5)), $"مركز التوزيع - {hub}", "Arrived at the local distribution hub");
            if (order.OrderStatus == OrderStatuses.Shipped) return;

            Add(OrderStatuses.OutForDelivery, t.AddDays(2.5).AddHours(rng.Next(0, 5)));
            if (order.OrderStatus == OrderStatuses.OutForDelivery) return;

            Add(OrderStatuses.Delivered, t.AddDays(2.7).AddHours(rng.Next(2, 9)));
        }

        private static string PickStatus(Random rng)
        {
            var roll = rng.Next(StatusWeights.Sum(s => s.Weight));
            foreach (var (status, weight) in StatusWeights)
            {
                if ((roll -= weight) < 0) return status;
            }
            return OrderStatuses.Delivered;
        }

        // Most customers live in Cairo, Giza and Alexandria; the rest are spread over the other governorates.
        private static string PickGovernorate(Random rng)
        {
            var roll = rng.Next(100);
            if (roll < 30) return "القاهرة";
            if (roll < 50) return "الجيزة";
            if (roll < 65) return "الإسكندرية";
            return EgyptData.Governorates[rng.Next(3, EgyptData.Governorates.Length)];
        }

        private static string RandomPhone(Random rng)
        {
            var prefix = new[] { "010", "011", "012", "015" }[rng.Next(4)];
            return prefix + rng.Next(10000000, 99999999);
        }

        // ------------------------------------------------------------------ 3. Help content for the AI assistant

        private static async Task SeedKnowledgeAsync(SmartSupportDbContext db, ILogger logger)
        {
            var admin = await db.Administrators.OrderBy(a => a.AdminId).FirstOrDefaultAsync();
            if (admin == null) return;

            var category = await db.ArticleCategories.FirstOrDefaultAsync(c => c.Name == "Shopping & Delivery");
            if (category == null)
            {
                category = new ArticleCategory { Name = "Shopping & Delivery", Description = "Ordering, paying, delivery and caring for your pieces." };
                db.ArticleCategories.Add(category);
                await db.SaveChangesAsync();
            }

            var articles = new (string Title, string Content)[]
            {
                ("Shipping fees and delivery times",
                 "Bayt El-Ateeq delivers all over Egypt. Shipping costs 40 EGP in Cairo and Giza, 55 EGP in Alexandria and 70 EGP in every other governorate. Orders of 3000 EGP or more ship free. Delivery takes about 2 days in Cairo and Giza, 3 days in Alexandria and up to 5 days elsewhere."),
                ("Cash on delivery",
                 "All orders are paid in cash to the courier when the order arrives. No card details are needed. Please have the exact amount ready if you can."),
                ("How to track your order",
                 "Open My orders and choose an order to see its tracking page, or use the Track order page with the order number and your phone number. The steps are: Pending, Processing, Shipped, Out for Delivery and Delivered. You can also ask this assistant for the status of an order by giving its order number."),
                ("Cancelling an order",
                 "An order can be cancelled from its tracking page while it is Pending or Processing. After it is shipped it can no longer be cancelled, but you can refuse the parcel or request a refund once it is delivered."),
                ("Caring for antiques and wooden frames",
                 "Dust wooden frames with a dry soft cloth. Do not use water or strong cleaners. Polish brass and copper with lemon and salt, then dry well. Keep mirrors and frames away from direct sunlight and humidity."),
                ("Returns and refunds for antiques",
                 "If your piece arrives damaged or is not as described, request a refund within 14 days of delivery from My orders. Refunds can only be requested for delivered orders and are reviewed by our support team.")
            };

            var added = 0;
            foreach (var (title, content) in articles)
            {
                if (await db.KnowledgeArticles.AnyAsync(a => a.Title == title)) continue;
                db.KnowledgeArticles.Add(new KnowledgeArticle
                {
                    CategoryId = category.CategoryId,
                    CreatedBy = admin.AdminId,
                    Title = title,
                    Content = content,
                    Status = "Published",
                    UpdatedAt = DateTime.UtcNow
                });
                added++;
            }

            var policies = new (string Name, string Value)[]
            {
                ("Shipping policy", "Shipping fee: 40 EGP Cairo/Giza, 55 EGP Alexandria, 70 EGP elsewhere in Egypt. Free shipping on orders of 3000 EGP or more."),
                ("Payment policy", "Payment is cash on delivery only. Prices are in Egyptian pounds (EGP)."),
                ("Cancellation policy", "Customers can cancel an order while it is Pending or Processing. Shipped orders cannot be cancelled.")
            };

            foreach (var (name, value) in policies)
            {
                if (await db.SystemPolicies.AnyAsync(p => p.PolicyName == name)) continue;
                db.SystemPolicies.Add(new SystemPolicy { PolicyName = name, PolicyValue = value, UpdatedBy = admin.AdminId, UpdatedAt = DateTime.UtcNow });
                added++;
            }

            if (added > 0)
            {
                await db.SaveChangesAsync();
                logger.LogInformation("Added {Count} store help articles / policies for the AI assistant.", added);
            }
        }
    }
}
