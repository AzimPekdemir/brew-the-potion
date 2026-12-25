using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

// Bestellungen oben rechts, die Zutaten als Bilder. Läuft über UI Toolkit wie das Menü,
// weil OnGUI in diesem Projekt Bilder zu hell zeigt. Aussehen: Menu.uss (.orders, .order)
public class OrderCards
{
    class Card
    {
        public VisualElement box, icons;
        public Label name, time;
        public int recipe = -1;
    }

    readonly GameObject host;
    readonly VisualElement list;
    readonly List<Card> cards = new List<Card>();

    // Nutzt dieselben Panel-Einstellungen wie das Menü; ohne Menü gibt es keine Karten
    public static OrderCards Create()
    {
        var menu = Object.FindAnyObjectByType<MenuController>();
        return menu != null ? new OrderCards(menu.GetComponent<UIDocument>().panelSettings) : null;
    }

    OrderCards(PanelSettings panel)
    {
        host = new GameObject("Bestellkarten");
        var doc = host.AddComponent<UIDocument>();
        doc.panelSettings = panel;
        doc.sortingOrder = -1; // unter dem Menü
        var root = doc.rootVisualElement;
        root.pickingMode = PickingMode.Ignore;
        root.style.position = Position.Absolute; // sonst teilt es sich die Höhe mit dem Menü
        root.style.left = 0;
        root.style.top = 0;
        root.style.right = 0;
        root.style.bottom = 0;
        list = Box("orders", root);
    }

    public void Show(GameManager gm)
    {
        int count = gm != null && gm.IsSpawned && gm.phase.Value == GameManager.Phase.Laeuft ? gm.orders.Count : 0;
        while (cards.Count < count) cards.Add(NewCard());
        for (int i = 0; i < cards.Count; i++)
        {
            var card = cards[i];
            card.box.style.display = i < count ? DisplayStyle.Flex : DisplayStyle.None;
            if (i >= count) continue;
            var order = gm.orders[i];
            if (card.recipe != order.recipe) Fill(card, order.recipe);
            int secs = Mathf.CeilToInt((float)System.Math.Max(0, order.expires - gm.Now));
            card.time.text = secs + "s";
            // Kurz vor Ablauf rot, ganz am Ende blinkend
            card.box.EnableInClassList("order--late", secs <= 15);
            card.box.EnableInClassList("order--blink", secs <= 10 && Mathf.Repeat(Time.time, 0.6f) < 0.3f);
        }
    }

    public void Destroy()
    {
        if (host != null) Object.Destroy(host);
    }

    Card NewCard()
    {
        var card = new Card { box = Box("order", list) };
        var head = Box("order__head", card.box);
        card.name = Text("order__name", head);
        card.time = Text("order__time", head);
        card.icons = Box("order__icons", card.box);
        return card;
    }

    static void Fill(Card card, int recipe)
    {
        card.recipe = recipe;
        card.name.text = Recipes.All[recipe].name;
        card.icons.Clear();
        foreach (var code in Recipes.All[recipe].codes)
        {
            var image = new Image { image = IngredientIcons.Tex(code), pickingMode = PickingMode.Ignore };
            image.AddToClassList("order__icon");
            card.icons.Add(image);
        }
    }

    static VisualElement Box(string style, VisualElement parent)
    {
        var element = new VisualElement { pickingMode = PickingMode.Ignore };
        element.AddToClassList(style);
        parent.Add(element);
        return element;
    }

    static Label Text(string style, VisualElement parent)
    {
        var label = new Label { pickingMode = PickingMode.Ignore };
        label.AddToClassList(style);
        parent.Add(label);
        return label;
    }
}
