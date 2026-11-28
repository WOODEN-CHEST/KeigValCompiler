using KeigValCompiler.Datapack.NumberProviders;

namespace KeigValCompiler.Datapack.DecimalRuntime;

/* The tables the decimal programs look values up in. In game each is a number provider file holding a balanced
 * tree of conditionals over INDEX, which a program assigns before it looks anything up, so that a lookup costs
 * one comparison for each halving of the table. Every table is read at INDEX, which is safe because a command
 * reads its tables at one index, and the next command to read one sets it again. The constants are written out
 * here, rather than worked out when the compiler starts, because the last bit Math gives may differ between
 * machines; the test project works every one of them out again to sixty digits, from the definitions given
 * here. */
internal static class DecimalTables
{
    // Static fields.
    internal static readonly Register INDEX = new("t.i");

    /* The exponential functions. The fraction of a power is split into k/64 and a rest below 1/64. */
    internal const int POWER_OF_TEN_STEPS = 64;

    /* The slope of 10^x is 10^x ln 10, which past 2^31 / 10^8 does not fit an int, so it is kept divided by
     * this. */
    internal const int SLOPE_DIVISOR = 4;

    /* 10^(k/64) * 10^8, to the nearest int. */
    internal static readonly IntTable POWERS_OF_TEN = new("powers_of_ten", INDEX, new int[]
    {
        100_000_000, 103_663_293, 107_460_783, 111_397_386, 115_478_198, 119_708_503, 124_093_776, 128_639_694,
        133_352_143, 138_237_223, 143_301_257, 148_550_802, 153_992_653, 159_633_854, 165_481_710, 171_543_790,
        177_827_941, 184_342_299, 191_095_297, 198_095_678, 205_352_503, 212_875_166, 220_673_407, 228_757_320,
        237_137_371, 245_824_407, 254_829_675, 264_164_832, 273_841_963, 283_873_596, 294_272_718, 305_052_789,
        316_227_766, 327_812_115, 339_820_833, 352_269_465, 365_174_127, 378_551_525, 392_418_976, 406_794_432,
        421_696_503, 437_144_481, 453_158_364, 469_758_882, 486_967_525, 504_806_572, 523_299_115, 542_469_094,
        562_341_325, 582_941_535, 604_296_390, 626_433_537, 649_381_632, 673_170_382, 697_830_585, 723_394_163,
        749_894_209, 777_365_030, 805_842_188, 835_362_547, 865_964_323, 897_687_132, 930_572_041, 964_661_620
    });

    /* What POWERS_OF_TEN rounds off, 10^(k/64) * 10^8 - POWERS_OF_TEN[k], to the nearest float. */
    internal static readonly FloatTable POWER_OF_TEN_RESIDUALS = new("power_of_ten_residuals", INDEX, new float[]
    {
        0f, -0.1562302f, -0.16786826f, -0.0005197624f, 0.46894583f, 0.049572997f,
        0.075171955f, 0.49369746f, 0.2163324f, -0.26421005f, 0.023696274f, -0.2827225f,
        -0.3940508f, 0.42879423f, -0.005681858f, -0.3657121f, 0.0038922802f, 0.24091105f,
        0.49704406f, -0.14496613f, -0.3542854f, 0.17963725f, -0.09154102f, 0.03183957f,
        -0.43383446f, -0.10798026f, -0.20206535f, 0.038609244f, 0.42643613f, 0.47587547f,
        -0.37907183f, 0.026702553f, 0.016837934f, 0.13934587f, -0.105744064f, 0.14731014f,
        0.2548377f, -0.074137f, -0.15154642f, 0.108304724f, 0.42858225f, 0.26110896f,
        -0.23991822f, -0.32935083f, 0.16586311f, -0.33325294f, -0.31850532f, -0.2988674f,
        0.19034909f, -0.2863926f, 0.23813282f, -0.34311444f, -0.4237887f, 0.41449824f,
        -0.14013366f, -0.26332524f, 0.3324558f, 0.2387758f, -0.23851818f, -0.042173825f,
        0.36006534f, 0.4473142f, -0.07030102f, -0.08880079f
    });

    /* 10^(k/64) * 10^8 * ln(10) / SLOPE_DIVISOR, to the nearest int: the slope of 10^x * 10^8 at k/64, from
     * 10^(k/64) itself rather than from its entry of POWERS_OF_TEN, divided down to fit. */
    internal static readonly IntTable POWER_OF_TEN_SLOPES = new("power_of_ten_slopes", INDEX, new int[]
    {
        57_564_627, 59_673_388, 61_859_399, 64_125_490, 66_474_595, 68_909_754, 71_434_120, 74_050_961,
        76_763_664, 79_575_742, 82_490_835, 85_512_715, 88_645_297, 91_892_633, 95_258_930, 98_748_543,
        102_365_992, 106_115_958, 110_003_296, 114_033_039, 118_210_403, 122_540_796, 127_029_824, 131_683_299,
        136_507_244, 141_507_904, 146_691_753, 152_065_501, 157_636_106, 163_410_778, 169_396_993, 175_602_501,
        182_035_335, 188_703_822, 195_616_596, 202_782_605, 210_211_125, 217_911_775, 225_894_521, 234_169_699,
        242_748_021, 251_640_592, 260_858_923, 270_414_950, 280_321_041, 290_590_022, 301_235_185, 312_270_312,
        323_709_688, 335_568_122, 347_860_965, 360_604_131, 373_814_116, 387_508_022, 401_703_576, 416_419_154,
        431_673_807, 447_487_283, 463_880_052, 480_873_337, 498_489_136, 516_750_252, 535_680_327, 555_303_866
    });

    /* Every table, whose files a datapack holds. */
    internal static readonly IReadOnlyList<ProviderTable> ALL = new ProviderTable[]
    {
        POWERS_OF_TEN, POWER_OF_TEN_RESIDUALS, POWER_OF_TEN_SLOPES
    };
}
