using Microsoft.AspNetCore.Mvc;
using DayFragancias.Models;

namespace DayFragancias.Controllers;

public class CatalogController : Controller
{
    private const string MaleTheme = "theme-male";
    private const string FemaleTheme = "theme-female";

    public IActionResult Male()
    {
        var model = new CatalogViewModel
        {
            Title = "Masculino",
            Subtitle = "Fragrâncias intensas, marcantes e sofisticadas.",
            Theme = MaleTheme,
            Perfumes = GetMaleMockPerfumes()
        };

        return View("Index", model);
    }

    public IActionResult Female()
    {
        var model = new CatalogViewModel
        {
            Title = "Feminino",
            Subtitle = "Fragrâncias vibrantes, delicadas e cheias de personalidade.",
            Theme = FemaleTheme,
            Perfumes = GetFemaleMockPerfumes()
        };

        return View("Index", model);
    }

    // Temporary mock data until the database is implemented.
    internal static List<PerfumeViewModel> GetMaleMockPerfumes() =>
    [
        new()
        {
            Id = 1,
            Name = "Noir Absolu",
            OlfactoryFamily = "Amadeirado / Especiado",
            Description = "Um amadeirado escuro e envolvente, com especiarias quentes que deixam um rastro elegante e misterioso.",
            Price = 289.90m,
            BottleImagePath = "~/images/perfumes/male-1.svg",
            Concentration = "Eau de Parfum",
            Longevity = "Alta (8h+)",
            TopNotes = ["Pimenta-preta", "Cardamomo", "Bergamota"],
            HeartNotes = ["Cedro", "Lavanda", "Noz-moscada"],
            BaseNotes = ["Vetiver", "Patchouli", "Âmbar"],
            Occasions = ["Noite", "Eventos formais", "Encontros"]
        },
        new()
        {
            Id = 2,
            Name = "Brisa Cítrica",
            OlfactoryFamily = "Cítrico / Aromático",
            Description = "Frescor imediato de cítricos com ervas aromáticas. Leve, limpo e perfeito para o calor.",
            Price = 179.90m,
            BottleImagePath = "~/images/perfumes/male-2.svg",
            Concentration = "Eau de Toilette",
            Longevity = "Moderada (4h a 6h)",
            TopNotes = ["Limão-siciliano", "Grapefruit", "Hortelã"],
            HeartNotes = ["Alecrim", "Gerânio", "Sálvia"],
            BaseNotes = ["Almíscar branco", "Cedro"],
            Occasions = ["Dia a dia", "Trabalho", "Verão"]
        },
        new()
        {
            Id = 3,
            Name = "Oceano Azul",
            OlfactoryFamily = "Aquático / Fresco",
            Description = "Inspirado na brisa do mar, combina notas marinhas com um fundo amadeirado suave.",
            Price = 219.90m,
            BottleImagePath = "~/images/perfumes/male-3.svg",
            Concentration = "Eau de Toilette",
            Longevity = "Moderada (5h a 7h)",
            TopNotes = ["Notas marinhas", "Tangerina", "Menta"],
            HeartNotes = ["Jasmim-d'água", "Sálvia", "Gengibre"],
            BaseNotes = ["Madeira flutuante", "Almíscar", "Musgo de carvalho"],
            Occasions = ["Dia a dia", "Praia", "Esportes"]
        },
        new()
        {
            Id = 4,
            Name = "Couro Selvagem",
            OlfactoryFamily = "Couro / Amadeirado",
            Description = "Couro marcante com toque defumado. Personalidade forte para quem quer ser lembrado.",
            Price = 349.90m,
            BottleImagePath = "~/images/perfumes/male-4.svg",
            Concentration = "Parfum",
            Longevity = "Muito alta (10h+)",
            TopNotes = ["Açafrão", "Pimenta-rosa"],
            HeartNotes = ["Couro", "Íris", "Tabaco"],
            BaseNotes = ["Bétula defumada", "Sândalo", "Oud"],
            Occasions = ["Noite", "Inverno", "Ocasiões especiais"]
        },
        new()
        {
            Id = 5,
            Name = "Vetiver Noturno",
            OlfactoryFamily = "Amadeirado / Terroso",
            Description = "Vetiver profundo e terroso equilibrado com cítricos, sofisticado e versátil.",
            Price = 259.90m,
            BottleImagePath = "~/images/perfumes/male-1.svg",
            Concentration = "Eau de Parfum",
            Longevity = "Alta (7h a 9h)",
            TopNotes = ["Bergamota", "Toranja"],
            HeartNotes = ["Vetiver", "Pimenta", "Cedro"],
            BaseNotes = ["Patchouli", "Fava tonka"],
            Occasions = ["Trabalho", "Jantares", "Outono"]
        },
        new()
        {
            Id = 6,
            Name = "Âmbar Real",
            OlfactoryFamily = "Oriental / Ambarado",
            Description = "Quente e opulento, o âmbar se mistura a resinas e baunilha para uma assinatura luxuosa.",
            Price = 329.90m,
            BottleImagePath = "~/images/perfumes/male-2.svg",
            Concentration = "Eau de Parfum",
            Longevity = "Muito alta (10h+)",
            TopNotes = ["Canela", "Laranja amarga"],
            HeartNotes = ["Âmbar", "Incenso", "Labdanum"],
            BaseNotes = ["Baunilha", "Benjoim", "Sândalo"],
            Occasions = ["Noite", "Inverno", "Festas"]
        },
        new()
        {
            Id = 7,
            Name = "Tabaco & Baunilha",
            OlfactoryFamily = "Oriental / Doce",
            Description = "Folhas de tabaco adocicadas pela baunilha e pelo cacau. Aconchegante e sedutor.",
            Price = 309.90m,
            BottleImagePath = "~/images/perfumes/male-3.svg",
            Concentration = "Eau de Parfum",
            Longevity = "Alta (8h+)",
            TopNotes = ["Folha de tabaco", "Especiarias"],
            HeartNotes = ["Cacau", "Fava tonka", "Flor de tabaco"],
            BaseNotes = ["Baunilha", "Frutas secas", "Madeiras"],
            Occasions = ["Encontros", "Noite", "Inverno"]
        },
        new()
        {
            Id = 8,
            Name = "Cedro Imperial",
            OlfactoryFamily = "Amadeirado / Aromático",
            Description = "Cedro nobre com lavanda e um toque de couro suave. Clássico moderno para qualquer hora.",
            Price = 239.90m,
            BottleImagePath = "~/images/perfumes/male-4.svg",
            Concentration = "Eau de Toilette",
            Longevity = "Moderada (5h a 7h)",
            TopNotes = ["Lavanda", "Bergamota", "Limão"],
            HeartNotes = ["Cedro do Atlas", "Gerânio"],
            BaseNotes = ["Couro suave", "Almíscar", "Musgo"],
            Occasions = ["Trabalho", "Dia a dia", "Reuniões"]
        }
    ];

    // Temporary mock data until the database is implemented.
    internal static List<PerfumeViewModel> GetFemaleMockPerfumes() =>
    [
        new()
        {
            Id = 101,
            Name = "Rosa Encantada",
            OlfactoryFamily = "Floral / Frutado",
            Description = "Rosas frescas com frutas vermelhas suculentas. Romântico, alegre e feminino.",
            Price = 249.90m,
            BottleImagePath = "~/images/perfumes/female-1.svg",
            Concentration = "Eau de Parfum",
            Longevity = "Alta (7h a 9h)",
            TopNotes = ["Lichia", "Framboesa", "Bergamota"],
            HeartNotes = ["Rosa damascena", "Peônia"],
            BaseNotes = ["Almíscar", "Cedro branco"],
            Occasions = ["Encontros", "Dia a dia", "Primavera"]
        },
        new()
        {
            Id = 102,
            Name = "Baunilha Dourada",
            OlfactoryFamily = "Doce / Gourmand",
            Description = "Baunilha cremosa com caramelo e um toque de amêndoas. Irresistível e aconchegante.",
            Price = 279.90m,
            BottleImagePath = "~/images/perfumes/female-2.svg",
            Concentration = "Eau de Parfum",
            Longevity = "Muito alta (10h+)",
            TopNotes = ["Pera", "Amêndoa"],
            HeartNotes = ["Caramelo", "Flor de laranjeira"],
            BaseNotes = ["Baunilha", "Fava tonka", "Praliné"],
            Occasions = ["Noite", "Inverno", "Festas"]
        },
        new()
        {
            Id = 103,
            Name = "Flor de Laranjeira",
            OlfactoryFamily = "Floral / Cítrico",
            Description = "Luminoso e solar, une a flor de laranjeira a cítricos frescos. Leveza para o dia.",
            Price = 199.90m,
            BottleImagePath = "~/images/perfumes/female-3.svg",
            Concentration = "Eau de Toilette",
            Longevity = "Moderada (4h a 6h)",
            TopNotes = ["Laranja", "Mandarina", "Neroli"],
            HeartNotes = ["Flor de laranjeira", "Jasmim"],
            BaseNotes = ["Almíscar branco", "Mel"],
            Occasions = ["Dia a dia", "Trabalho", "Verão"]
        },
        new()
        {
            Id = 104,
            Name = "Paixão Escarlate",
            OlfactoryFamily = "Floral / Oriental",
            Description = "Intenso e sensual: rosa vermelha, especiarias e âmbar em uma combinação ousada.",
            Price = 319.90m,
            BottleImagePath = "~/images/perfumes/female-4.svg",
            Concentration = "Parfum",
            Longevity = "Muito alta (10h+)",
            TopNotes = ["Pimenta-rosa", "Cereja"],
            HeartNotes = ["Rosa vermelha", "Jasmim sambac"],
            BaseNotes = ["Âmbar", "Patchouli", "Baunilha"],
            Occasions = ["Noite", "Ocasiões especiais", "Encontros"]
        },
        new()
        {
            Id = 105,
            Name = "Pétalas de Cereja",
            OlfactoryFamily = "Floral / Doce",
            Description = "Flor de cerejeira delicada com notas açucaradas. Doce na medida certa.",
            Price = 229.90m,
            BottleImagePath = "~/images/perfumes/female-1.svg",
            Concentration = "Eau de Parfum",
            Longevity = "Alta (6h a 8h)",
            TopNotes = ["Cereja", "Amêndoa amarga"],
            HeartNotes = ["Flor de cerejeira", "Rosa"],
            BaseNotes = ["Baunilha", "Almíscar", "Sândalo"],
            Occasions = ["Dia a dia", "Passeios", "Primavera"]
        },
        new()
        {
            Id = 106,
            Name = "Jasmim Solar",
            OlfactoryFamily = "Floral / Solar",
            Description = "Jasmim radiante com coco e um fundo cremoso. Sensação de sol na pele.",
            Price = 269.90m,
            BottleImagePath = "~/images/perfumes/female-2.svg",
            Concentration = "Eau de Parfum",
            Longevity = "Alta (7h a 9h)",
            TopNotes = ["Bergamota", "Coco"],
            HeartNotes = ["Jasmim", "Ylang-ylang", "Tiaré"],
            BaseNotes = ["Baunilha", "Sândalo"],
            Occasions = ["Verão", "Praia", "Festas ao ar livre"]
        },
        new()
        {
            Id = 107,
            Name = "Frutas Vermelhas",
            OlfactoryFamily = "Frutado / Doce",
            Description = "Explosão de morango, amora e groselha. Divertido, vibrante e jovial.",
            Price = 189.90m,
            BottleImagePath = "~/images/perfumes/female-3.svg",
            Concentration = "Eau de Toilette",
            Longevity = "Moderada (4h a 6h)",
            TopNotes = ["Morango", "Amora", "Groselha"],
            HeartNotes = ["Peônia", "Magnólia"],
            BaseNotes = ["Algodão-doce", "Almíscar"],
            Occasions = ["Dia a dia", "Faculdade", "Passeios"]
        },
        new()
        {
            Id = 108,
            Name = "Lírio Branco",
            OlfactoryFamily = "Floral / Atalcado",
            Description = "Elegante e limpo, com lírio, íris e um fundo atalcado. Sofisticação discreta.",
            Price = 299.90m,
            BottleImagePath = "~/images/perfumes/female-4.svg",
            Concentration = "Eau de Parfum",
            Longevity = "Alta (7h a 9h)",
            TopNotes = ["Aldeídos", "Bergamota"],
            HeartNotes = ["Lírio", "Íris", "Muguet"],
            BaseNotes = ["Almíscar", "Talco", "Cedro"],
            Occasions = ["Trabalho", "Eventos formais", "Casamentos"]
        }
    ];
}
