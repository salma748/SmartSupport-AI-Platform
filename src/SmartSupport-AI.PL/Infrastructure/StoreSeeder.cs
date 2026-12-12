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
            new("frames", "براويز خشب", "براويز خشب مرسومة ومنقوشة بالإيد، بأشكال مقوّسة وكلاسيك وألوان دافية، لصورك ولوحاتك."),
            new("brass", "نحاسيات", "طبليات وصواني وبرادات وأطقم تقديم من النحاس الأصفر المنقوش يدوياً، للضيافة والديكور."),
            new("lamps", "فوانيس وأباجورات", "فوانيس وأباجورات ونجف بزجاج موزاييك ومعشّق، بتملى البيت نور دافي وظلال ملونة."),
            new("ceramics", "خزف وفخار", "أطباق وسلطانيات ومزهريات وأطقم من الخزف والفخار المرسوم يدوياً، للتقديم والتعليق."),
            new("clocks", "ساعات حائط", "ساعات حائط بتصميمات مختلفة: مطرّزة وزجاج معشّق وورد بارز ورسومات ريفية."),
            new("mirrors", "مرايا", "مرايا بإطارات مميزة: ورد معدني وزجاج معشّق وأحجار طبيعية وخشب منحوت."),
            new("boxes", "صناديق وعلب خشب", "صناديق وعلب خشب مرسومة ومكسية قماش ومطعّمة بالصدف، للمجوهرات والهدايا والذكريات."),
            new("decor", "تحف وديكور", "تحف وقطع ديكور دهبي وكريستال ورخام، من الشجر والعصافير للمباخر والأباجورات، تضيف لمسة فخامة لأي ركن.")
        };

        private static readonly Prod[] Products =
        {
            // --- براويز خشب
            new("frames", "برواز خشب جوز منحوت يدوياً 30×40", ".", "خشب جوز", "خان الخليلي، القاهرة", 380, 14, true),
            new("frames", "برواز بلوط كلاسيك مقاس", "", "خشب بلوط", "الفيوم", 420, 25),
            new("frames", "برواز ازرق مع و رود بيضاء", "", "خشب ماهوجني", "الحسين، القاهرة", 470, 9),
            new("frames", "برواز بيج كلاسيك", ".", "خشب زان مذهّب", "دمياط", 300, 5),
            new("frames", "برواز بنى كلاسيك 50×70", ".", "خشب موسكي", "القاهرة", 520, 30),
            new("frames", "برواز ذهبى", ".", "خشب زان", "الإسكندرية", 350, 12),
            new("frames", "برواز اخضر رستيك", "", "خشب معالج", "المنصورة", 200, 0),
            new("frames", "برواز أحمر طوبي بنقوش", "", "خشب أرو", "الأقصر", 250, 7),

            // --- نحاسيات
            new("brass", "طبلية نحاس منقوشة على حامل خشب", "صينية نحاس أصفر كبيرة بنقوش عربية محفورة يدوياً، مركّبة على حامل خشب زان قابل للطي بأطراف نحاسية. تنفع ترابيزة قهوة أو قطعة ديكور في الصالون.", "نحاس أصفر وخشب زان", "خان الخليلي، القاهرة", 4200, 10, true),
            new("brass", "طقم قهوة عربي نحاس 8 قطع", "طقم ضيافة كامل: دلة قهوة وسكرية بغطاء و6 فناجين على قاعدة، كله نحاس منقوش يدوياً، ومعاه صينية خوص مجدولة.", "نحاس أصفر منقوش", "الحسين، القاهرة", 3600, 6),
            new("brass", "براد شاي نحاس منقوش بمقبض", "براد شاي من النحاس الأصفر بنقوش نباتية محفورة على كامل البدن، بمقبض علوي وغطاء بزرار نحاس. للاستخدام اليومي أو العرض.", "نحاس أصفر", "الإسكندرية", 1850, 3),
            new("brass", "طاسة نحاس كبيرة بمقابض", "طاسة نحاس عميقة بنقوش ورود بارزة ومقبضين على شكل طاووس، واقفة على رجول صغيرة. تتملي ميه وورد وشموع عائمة في المدخل.", "نحاس مصبوب", "الغورية، القاهرة", 2400, 8),
            new("brass", "براد شاي مغربي نحاس مع صينية", "براد شاي على الطراز المغربي بمنقار طويل ورجول صغيرة، نحاس لامع بنقوش محفورة، ومعاه صينية تقديم منقوشة.", "نحاس مطلي ذهب", "خان الخليلي، القاهرة", 2750, 4),
            new("brass", "طقم سفرة نحاس بصينية وأكواب", "طقم تقديم نحاس: صينية مستديرة بحافة منقوشة، كوباية وأربع سلطانيات بأحجام مختلفة ومعلقة مزخرفة. مناسب للعزايم والهدايا.", "نحاس أصفر", "طنطا", 2900, 11),
            new("brass", "طقم أطباق نحاس منقوشة 6 قطع", "ستة أطباق نحاس لامعة، كل طبق في نصه نقشة دائرية دقيقة محفورة بالإيد. تنفع للتقديم أو تتعلق على الحيطة كديكور.", "نحاس أصفر لامع", "القاهرة", 1950, 9),
            new("brass", "طقم صواني نحاس مخرّمة 3 مقاسات", "ثلاث صواني دائرية بمقاسات متدرجة، بحواف مخرّمة ونقوش أرابيسك كاملة. تنفع للتقديم أو تتعلق على الحيطة كطقم ديكور.", "نحاس أصفر منقوش", "سوق الجمعة، القاهرة", 3400, 2),

            // --- فوانيس وأباجورات
            new("lamps", "تعليقة موزاييك كرة واحدة", "تعليقة سقف على شكل كرة من الموزاييك الملوّن بنقشة نجمة، بسلسلة وقاعدة نحاس منقوشة. بتعمل ظلال ملونة جميلة على الحيطان.", "نحاس وزجاج موزاييك", "خان الخليلي، القاهرة", 950, 40, true),
            new("lamps", "فانوس مكتب مخرّم بزجاج ملوّن", "فانوس صغير من المعدن المخرّم بلون فضي دهبي، بشبابيك زجاج أحمر وعنبري وحلقة للتعليق. ينفع على الترابيزة أو الكومودينو بشمعة أو لمبة صغيرة.", "معدن مخرّم وزجاج ملوّن", "الغورية، القاهرة", 480, 22),
            new("lamps", "طقم 3 فوانيس شمع مخرّمة", "ثلاث فوانيس بأحجام مختلفة من المعدن المخرّم بلون برونزي، بزجاج شفاف وبيتها مكان للشمع. شكلها حلو في البلكونة أو المدخل.", "معدن مخرّم وزجاج", "الغورية، القاهرة", 1350, 18),
            new("lamps", "فانوس أرضي بزجاج معشّق", "فانوس أرضي كبير من النحاس الغامق بزجاج معشّق بألوان الأخضر والأحمر والأزرق، بقبة مخرّمة وحلقة علوية. قطعة أساسية لركن رمضاني.", "نحاس وزجاج معشّق", "الجمالية، القاهرة", 2200, 15),
            new("lamps", "نجفة موزاييك 3 كرات", "نجفة من ثلاث كرات موزاييك ملوّنة على سلاسل بأطوال مختلفة، بتنور الأوضة بإضاءة دافية ونقوش ملونة على السقف والحيطان.", "نحاس وزجاج موزاييك", "الجمالية، القاهرة", 2800, 8),
            new("lamps", "فانوس معلّق بزجاج معشّق", "فانوس سداسي معلّق بسلاسل نحاس، كل جوانبه زجاج معشّق بنقشة وردة ملونة وقبة مخرّمة. يتعلق في المدخل أو البلكونة.", "نحاس وزجاج معشّق", "طنطا", 1650, 20),
            new("lamps", "أباجورة موزاييك بحامل مقوّس", "أباجورة مكتب بكرة موزاييك ملوّنة معلقة في حامل نحاس مقوّس على قاعدة منقوشة. إضاءة هادية للصالون أو أوضة النوم.", "نحاس وزجاج موزاييك", "الغورية، القاهرة", 1150, 13),
            new("lamps", "طقم فانوسين مخرّمين ذهبي", "فانوسين بقبة على الطراز الإسلامي بلون دهبي، جسمهم كله مخرّم بنقوش هندسية بتطلع ضوء دافي. واحد كبير وواحد صغير.", "معدن مطلي ذهبي", "خان الخليلي، القاهرة", 1450, 0),

            // --- خزف وفخار
            new("ceramics", "طبق تعليق كريمي بنقوش خضراء", "طبق خزف كبير للتعليق، أرضيته كريمي ونقوشه نباتية بالأخضر والأصفر والأحمر مرسومة بالإيد. ينفع على الحيطة أو على حامل.", "خزف مرسوم يدوياً", "الفيوم", 650, 24, true),
            new("ceramics", "طبق خزف مرسوم أحمر وأخضر", "طبق ديكور مرسوم بالإيد بنقشة ماندالا بالأحمر الطوبي والأخضر، بحواف مزخرفة بورود صغيرة. معاه حامل للعرض.", "خزف مرسوم يدوياً", "الفسطاط، القاهرة", 550, 30),
            new("ceramics", "طبق خزف بورود زرقاء وحمراء", "طبق خزف عميق مرسوم بالإيد بورود وفروع بالأزرق والأحمر على أرضية بيضا. للتقديم أو التعليق.", "خزف مزجّج", "الإسكندرية", 480, 10),
            new("ceramics", "طقم ديكور خزف كحلي", "طقم من مزهريتين وأطباق خزف بلون كحلي غامق، مرسوم عليهم ورد برتقالي وأبيض ونقوش ملونة. يملى رف أو ترابيزة جانبية.", "خزف مزجّج", "الفسطاط، القاهرة", 1800, 9),
            new("ceramics", "طقم إبريق و4 أكواب وردي", "إبريق صغير و4 أكواب من الفخار بلون وردي لامع وحرف دهبي، على صينية خشب مستديرة. ينفع للشاي أو للعرض.", "فخار مزجّج", "قنا", 620, 35),
            new("ceramics", "طقم 4 سلطانيات خزف أزرق", "أربع سلطانيات خزف بتزجيج أزرق فاتح منقّط ولمسة بني على الحافة. آمنة للأكل وتنفع للشوربة والسلطة.", "خزف مزجّج", "القاهرة", 560, 7),
            new("ceramics", "طقم سلطانيتين بعصافير زرقاء", "سلطانيتين بأحجام مختلفة، أرضيتهم كريمي مرسوم عليهم عصافير زرقاء وورد أحمر صغير. شكلهم ريفي وحلو في المطبخ.", "خزف مرسوم يدوياً", "الإسكندرية", 420, 28),
            new("ceramics", "مزهرية كبيرة بورود برتقالية", "مزهرية خزف كبيرة أرضيتها كريمي، عليها ورد برتقالي وأوراق رمادي وكحلي مرسومة بالإيد، وحافة مزخرفة بالأحمر.", "خزف مرسوم يدوياً", "الفيوم", 950, 16),

            // --- ساعات حائط
            new("clocks", "ساعة كلاسيك بميناء فضي بارز", "ساعة حائط بإطار بني غامق، ميناها فضي بنقوش ورد بارزة وأرقام سودا كبيرة واضحة. ماكينة كوارتز هادية من غير تكتكة عالية.", "إطار بلاستيك ومعدن", "دمياط", 750, 18, true),
            new("clocks", "ساعة بإطار ورد بارز", "ساعة حائط ميناها كلاسيك بأرقام رومانية، حواليها إطار كبير من ورد وأوراق بارزة بلون وردي باهت ورمادي. قطعة فنية للصالون.", "ريزن معالج", "خان الخليلي، القاهرة", 1650, 12),
            new("clocks", "ساعة كريمي بحافة متموجة", "ساعة حائط بإطار كريمي متموج، ميناها مرسوم عليه ورد وردي صغير وعقارب سودا. لطيفة لأوضة النوم أو المطبخ.", "سيراميك", "القاهرة", 620, 20),
            new("clocks", "ساعة مطرّزة بإكليل ورد", "ساعة حائط ميناها قماش كتان مطرّز بالإيد بإكليل ورد وأوراق، بعقارب دهبي وحرف قماش. قطعة هاند ميد مميزة.", "قماش مطرّز وخشب", "المنصورة", 780, 14),
            new("clocks", "ساعة ثمانية زرقاء برسمة وز", "ساعة حائط بإطار ثماني الشكل بلون أزرق، ميناها مرسوم عليه وزتين وورد صغير بستايل ريفي قديم.", "خشب معالج", "الإسكندرية", 690, 8),
            new("clocks", "ساعة بيضاء بنقوش حمراء", "ساعة حائط بيضاء مستديرة، عليها نقوش دمشقي بارزة باللون الأحمر وعقارب حمرا مزخرفة. شكلها هادي ومناسب للمطبخ.", "خشب مرسوم", "القاهرة", 560, 26),
            new("clocks", "ساعة سماوي بورد أبيض", "ساعة حائط كبيرة بلون أزرق سماوي مرسوم عليها ورد أبيض، ميناها أبيض بأرقام رومانية سودا.", "خشب مرسوم يدوياً", "دمياط", 890, 5),
            new("clocks", "ساعة زجاج معشّق بعصافير", "ساعة حائط من الزجاج المعشّق، حواليها عصافير وورد وأوراق شجر ملونة، وميناها أبيض بأرقام رومانية. بتلمع جداً لو جنب شباك.", "زجاج معشّق ورصاص", "خان الخليلي، القاهرة", 1950, 6),

            // --- مرايا
            new("mirrors", "مرآة بيضاوية بورود وردي", "مرآة بيضاوية بإطار معدن متشابك على شكل فروع، عليها ورود وردي وبيج بارزة. لمدخل البيت أو التسريحة.", "معدن ومرآة", "دمياط", 2100, 6, true),
            new("mirrors", "مرآة دائرية بورد معدني ذهبي", "مرآة دائرية بإطار دهبي رفيع، طالع منه على الجنب فرع ورد معدني دهبي. شيك جداً فوق كونسول أو ترابيزة مدخل.", "معدن مطلي ذهبي", "القاهرة", 1850, 10),
            new("mirrors", "مرآة ثمانية بزجاج مرسوم", "مرآة ثمانية الشكل بإطار زجاج مرسوم من ورا بالإيد، بنقوش دهبي على أخضر غامق وحواف متموجة.", "خشب وزجاج مرسوم", "الإسكندرية", 1650, 8),
            new("mirrors", "مرآة بإطار زنابق محفورة", "مرآة مستديرة بإطار خشب منحوت على شكل زنابق بيضا وأوراق خضرا، وحلقة داخلية نحاسي منقوشة. قطعة فنية كبيرة.", "خشب منحوت ومرسوم", "القاهرة", 2400, 15),
            new("mirrors", "مرآة دائرية بإطار زجاج معشّق", "مرآة مستديرة بإطار عريض من الزجاج المعشّق بأوراق شجر بألوان باستيل. بتدي ألوان جميلة للأوضة.", "زجاج معشّق", "الفيوم", 1450, 11),
            new("mirrors", "مرآة مستطيلة خشب وزجاج معشّق", "مرآة مستطيلة بإطار خشب بني، وحواليها برواز زجاج معشّق بورد أزرق وأحمر وأبيض. للصالون أو السفرة.", "خشب وزجاج معشّق", "خان الخليلي، القاهرة", 2300, 5),
            new("mirrors", "مرآة مقوّسة بإطار قماش مشجّر", "مرآة طويلة قوسها من فوق، بإطار مكسي قماش مشجّر بورد وعصافير بألوان دافية. تتسند على الأرض أو تتعلق.", "خشب وقماش", "المنصورة", 1250, 22),
            new("mirrors", "مرآة دائرية بأحجار وحبل جوت", "مرآة مستديرة بإطار من أحجار كريستال طبيعية ملونة بين حلقتين من حبل الجوت. ستايل بوهيمي هادي.", "أحجار طبيعية وجوت", "الحسين، القاهرة", 1380, 0),

            // --- صناديق وعلب خشب
            new("boxes", "صندوق خشب مطعّم بالصدف", "صندوق خشب عتيق محفور بنقوش ورد، ومطعّم بالصدف على الغطا، بقفل نحاس. للمجوهرات أو الحاجات الصغيرة الغالية.", "خشب جوز وصدف", "خان الخليلي، القاهرة", 890, 16, true),
            new("boxes", "علبة مجوهرات قطيفة خضراء", "علبة صغيرة في حجم الكف، غطاها قطيفة خضرا وجسمها قماش مشجّر بنقوش شرقية، بقفل نحاس صغير. هدية لطيفة.", "خشب وقماش", "الحسين، القاهرة", 380, 14),
            new("boxes", "علبة مبطّنة بورد أحمر", "علبة خشب مستطيلة، من جوا مبطّنة قماش أحمر وغطاها مشجّر بورد أحمر كبير، ومن برا كريمي بأوراق خضرا.", "خشب مكسي قماش", "الأقصر", 450, 7),
            new("boxes", "علبة خشب بغطاء مشجّر", "علبة خشب بلون رمادي زيتي، غطاها من جوا مطرّز بورد كبير بالبرتقالي والأخضر. للإكسسوارات أو الذكريات.", "خشب وقماش مطرّز", "دمياط", 420, 21),
            new("boxes", "صندوق خشب مرسوم بأرجل", "صندوق خشب على أرجل صغيرة بغطاء بمقبض، مرسوم على كل جوانبه ورد أحمر وأزرق بستايل شرقي.", "خشب مرسوم يدوياً", "القاهرة", 650, 27),
            new("boxes", "صندوق تركواز بورد أبيض", "صندوق بلون تركواز، غطاه عليه ورد أبيض بارز وحوافه متزوقة بالدهبي، بقفل نحاس قديم.", "خشب مرسوم", "الفيوم", 550, 19),
            new("boxes", "صندوق بزخارف قيشاني", "صندوق خشب مربع، كل وشوشه عليها زخارف بستايل القيشاني بالبرتقالي والكحلي، بزوايا وقفل نحاس.", "خشب مرسوم ونحاس", "الحسين، القاهرة", 980, 9),
            new("boxes", "علبة خشب بغطاء ماندالا", "علبة خشب بني غامق، غطاها مرسوم بنقشة ماندالا بالأحمر والتركواز والدهبي، بقفل نحاس. هدية مميزة.", "خشب مرسوم يدوياً", "المنصورة", 480, 32),

            // --- تحف وديكور
            new("decor", "شجرة ذهبية على قاعدة رخام", "تحفة على شكل شجرة بأوراق معدن دهبي، مثبتة على قاعدة رخام أبيض. للمكتب أو ترابيزة الصالون.", "معدن مطلي ذهبي ورخام", "القاهرة", 1350, 12, true),
            new("decor", "تحفة ورق جنكة ذهبي", "تحفة ديكور من ورقتين جنكة كبار بلون دهبي مضلّع، على قاعدة رخام أبيض. لمسة مودرن للأرفف.", "معدن مطلي ذهبي ورخام", "القاهرة", 990, 15),
            new("decor", "طقم 3 عصافير ذهبية", "ثلاث عصافير من المعدن بلون دهبي لامع على قواعد صغيرة. تتحط على ترابيزة الصالون أو المكتب.", "معدن مطلي ذهبي", "القاهرة", 850, 8),
            new("decor", "كرة أرضية كريستال بأيدي ذهبية", "كرة أرضية من الكريستال الشفاف عليها القارات بالدهبي، شايلاها إيدين دهبي على قاعدة شفافة. هدية مكتب فخمة.", "كريستال ومعدن مطلي", "القاهرة", 1650, 10),
            new("decor", "مبخرة بخط عربي في إطار ذهبي", "مبخرة سيراميك أبيض عليها خط عربي دهبي وغطاء مخرّم، جوه إطار معدن دهبي على شكل قطرة.", "سيراميك ومعدن مطلي", "خان الخليلي، القاهرة", 1480, 6),
            new("decor", "طقم 3 مباخر ذهبية", "ثلاث مباخر صغيرة بأغطية مخرّمة على شكل قبة وطبق تحتها، بلون دهبي لامع. للبخور أو كديكور.", "معدن مطلي ذهبي", "خان الخليلي، القاهرة", 1100, 7),
            new("decor", "أباجورة فيل مرسوم", "أباجورة على شكل فيل كريمي مرسوم عليه سرج ملون بنقوش ورد، وشمسية خوص مجدولة. إضاءة دافية لأوضة الأطفال أو الصالون.", "ريزن مرسوم وخوص", "القاهرة", 1250, 13),
            new("decor", "فازة وجه سيدة بقبعة ورد", "فازة على شكل تمثال نصفي لسيدة بقبعة ورد صناعي، وفستان أخضر زيتوني. قطعة ديكور ناعمة للكونسول.", "ريزن مرسوم", "القاهرة", 1620, 4),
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