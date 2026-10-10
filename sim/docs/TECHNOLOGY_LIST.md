# Technology list

Generated from `Races/Technology/technologies.json` by `tools/tech_tree_drawio.js`; don't edit by hand.
How the system works: [TECHNOLOGY.md](TECHNOLOGY.md). Diagram: [technology-tree.drawio](technology-tree.drawio).

94 technologies. "Learned by" lists activities, strongest first. Governments (marked ⚑) exclude each other. † = only its own activities or another race teach it.

## Primal

| Technology | Branch | Needs | Learned by | Effects | Brings |
|---|---|---|---|---|---|
| **Foraging Lore** | Food | - | gathering food | +5% food | Knowing which berries and roots are safe |
| **Stone Tools** | Crafting | - | hunting, cutting wood, gathering food | +5% all gathering | Hand axes, Scrapers |
| **Fire** | Crafting | - | cutting wood, hunting, gathering food | -10% disease, +5% winter food | Cooking, Warmth through winter |
| **Spear Hunting** | Animals | Stone Tools | hunting | +15% hunting | Spears |
| **Huts & Shelters** | Building | Stone Tools | building, cutting wood | - | Huts (8 people) |
| **Oral Tradition** | Society | - | living together | +5% research | Stories, Passing on knowledge |
| **Animism** | Magic | - | faith & hardship, living together | - | Spirits of land, beast and sky |

## Tribal

| Technology | Branch | Needs | Learned by | Effects | Brings |
|---|---|---|---|---|---|
| **Basket Weaving** | Food | Foraging Lore | gathering food | -25% carrying loads home, -10% spoilage, +0.05 years of food storage | Baskets |
| **Trails & Paths** | Exploration | Foraging Lore | exploring, gathering food | -15% walking out to work, -15% carrying loads home | Paths between gathering grounds; roads between settlements on the map |
| **Smoking & Drying** | Food | Fire | gathering food, hunting | -25% spoilage, +10% winter food, +0.1 years of food storage | Smoked meat, Dried fruit |
| **Herbal Medicine** | Society | Foraging Lore | gathering food, faith & hardship | -20% disease | Healing herbs, Poultices |
| **Plant Lore** | Food | Basket Weaving | gathering food | +3% food | Seeds, Knowing where plants grow back |
| **Fishing** | Food | Spear Hunting | gathering food, hunting | +5% food | Fish spears, Weirs |
| **Tracking** | Animals | Spear Hunting | hunting, exploring | +10% hunting | Reading tracks and spoor |
| **Hide Tanning** | Animals | Spear Hunting, Fire | hunting | - | Leather |
| **Leather Clothing** | Crafting | Hide Tanning | hunting | -10% disease, +5% winter food | Clothes, Boots |
| **Animal Taming** | Animals | Tracking | hunting | +10% hunting | Hunting dogs |
| **Bow & Arrow** | Warfare | Tracking | hunting | +15% hunting, -10% accidents | Bows, Archers |
| **Woodworking** | Crafting | Stone Tools | cutting wood | +15% wood | Wooden tools, Handles, Timber houses (12 people) |
| **Rafts & Canoes** | Exploration | Woodworking | exploring, cutting wood | - | Rafts, Dugout canoes |
| **Kinship & Clans** | Society | Oral Tradition, population 15 | living together | +5% births | Clans, Elders |
| **Tribal Council** | Society | Kinship & Clans, population 25 | living together | +5% research | Council of elders |
| **Palisades** | Building | Woodworking, Kinship & Clans | building, cutting wood | -15% accidents | Wooden walls |
| **Burial Rites** | Magic | Animism | faith & hardship | -5% disease | Graves, Funeral rites |
| **Shamanism** | Magic | Animism, Herbal Medicine | faith & hardship | -5% disease | Shamans, Trance rituals |
| **Crystal Lore** † | Magic | Animism | rare stones | - | Charms of glowing stone |
| **Mining** | Crafting | Stone Tools | mining, rare ore, building | +15% ore | Quarries, Mines |
| **Barter** | Exploration | Oral Tradition, met 1 race | meeting races | +25% learning from others | Trading with strangers |

## Ancient

| Technology | Branch | Needs | Learned by | Effects | Brings |
|---|---|---|---|---|---|
| **Orchards & Tree Planting** | Food | Plant Lore, Woodworking | gathering food, cutting wood | +5% food, +10% wood | Orchards, Planted woods |
| **Agriculture** | Food | Plant Lore, population 30 | gathering food | +25% food | Fields, Farmers |
| **Pottery** | Crafting | Fire, Basket Weaving | building, gathering food | -20% spoilage, +0.1 years of food storage | Pots, Kilns |
| **Granaries** | Building | Pottery, Agriculture | building, gathering food | -30% spoilage, +10% winter food, +0.2 years of food storage | Granaries |
| **Wells** | Building | Masonry | building, living together | -10% disease, +50% healthy town size | Stone-lined wells, Clean water for bigger villages |
| **Irrigation** | Food | Agriculture | gathering food | +15% food, -25% poor harvests | Ditches, Water channels |
| **Animal Husbandry** | Animals | Animal Taming, Agriculture | hunting, gathering food | +10% food, +10% hunting, -15% carrying loads home | Herds, Milk, Wool, Pack animals |
| **Weaving & Textiles** | Crafting | Animal Husbandry, Basket Weaving | hunting, building, gathering food | -10% disease | Looms, Cloth |
| **Horseback Riding** | Animals | Animal Husbandry | exploring, hunting | +25% learning from others, +5% hunting, -15% walking out to work | Riders, Mounted scouts |
| **Copper Working** | Crafting | Mining, Pottery | mining | +5% ore | Copper tools, Smelting |
| **Bronze Working** | Crafting | Copper Working | mining, meeting races | +10% ore, +5% all gathering | Bronze tools |
| **Masonry** | Building | Mining, Huts & Shelters | building, mining | +15% building | Stone houses (16 people), Walls |
| **Master Builders** | Building | Huts & Shelters, Chiefdom | building, living together | +5% building | Building companies (a master and up to 5 companions) |
| **Sailing** | Exploration | Rafts & Canoes, Weaving & Textiles | exploring | +10% learning from others | Sailboats |
| **Pictographs** | Society | Oral Tradition, Pottery | living together | +5% research | Marks on clay, Tallies |
| **Calendar & Astronomy** | Society | Pictographs, Agriculture | gathering food, faith & hardship | +5% food, -20% poor harvests | Calendars, Planting seasons |
| **Chiefdom** | Society | Tribal Council, population 40 | living together | +5% research, +5% building | Chiefs |
| **Bronze Weapons** | Warfare | Bronze Working, Spear Hunting | hunting, mining | +10% hunting, -10% accidents | Bronze swords, Shields |
| **Ritualism** | Magic | Shamanism, Burial Rites | faith & hardship | - | Ritual circles, Offerings |
| **Magic Stones** | Magic | Crystal Lore, Mining | rare stones, rare ore | +5% research | Mana stones |
| **Rune Carving** | Magic | Crystal Lore, Pictographs | rare stones, faith & hardship | - | Runes |
| **Priesthood** | Magic | Ritualism, Chiefdom | faith & hardship | +5% research | Priests, Shrines |

## Classical

| Technology | Branch | Needs | Learned by | Effects | Brings |
|---|---|---|---|---|---|
| **Writing** | Society | Pictographs, population 50 | living together | +10% research | Scribes, Records |
| **Code of Laws** | Society | Writing, Chiefdom | living together | -10% accidents | Written laws, Judges |
| **Mathematics** | Society | Writing | building, living together | +10% building | Measurement, Geometry |
| **Physicians** | Society | Herbal Medicine, Writing | living together, faith & hardship | -20% disease | Physicians |
| **Quarantine** | Society | Physicians, Code of Laws | living together, faith & hardship | -50% epidemics | Closing a sick town, Turning away sick travellers |
| **Philosophy** | Society | Code of Laws, Mathematics | living together, meeting races | +10% research | Schools of thought |
| **Currency** | Exploration | Barter, Bronze Working | meeting races, mining | +25% learning from others | Coins, Markets |
| **Iron Working** | Crafting | Bronze Working | mining | +20% ore, +5% all gathering | Iron tools, Bloomeries |
| **Carpentry** | Building | Woodworking, Bronze Working | cutting wood, building | +15% building, +5% wood | Timber frames, Saws |
| **The Wheel & Carts** | Building | Animal Husbandry, Carpentry | building, exploring | -20% carrying loads home, +10% building | Carts, Wagons |
| **Mortar & Arches** | Building | Masonry, Mathematics | building | +15% building | Arches, Large houses (20 people) |
| **Sanitation** | Building | Mortar & Arches, Wells | building, living together | -10% disease, +100% healthy town size, -20% epidemics | Drains and sewers, Aqueducts, Public baths |
| **Roads** | Exploration | The Wheel & Carts, Trails & Paths, Masonry | building, exploring | -20% walking out to work, -5% carrying loads home, +10% learning from others | Paved roads |
| **The Plough** | Food | Agriculture, Animal Husbandry, Iron Working | gathering food | +20% food | Iron ploughs, Oxen teams |
| **Brewing** | Food | Pottery, Agriculture | gathering food | +5% births | Ale, Mead, Taverns |
| **Trade Routes** | Exploration | Currency, The Wheel & Carts | meeting races, exploring | +50% learning from others, +3% all gathering | Caravans, Merchants |
| **Iron Weapons** | Warfare | Iron Working, Bronze Weapons | mining, hunting | -10% accidents | Iron swords, Spearmen |
| **Mounted Warfare** | Warfare | Horseback Riding, Bronze Weapons | hunting, exploring | +5% hunting | Cavalry |
| **Fortifications** | Warfare | Mortar & Arches, Palisades | building | -15% accidents | Stone walls, Towers |
| **Elemental Magic** | Magic | Magic Stones, Rune Carving | rare stones, faith & hardship | +5% wood, +5% ore | Fire, water, earth and air magic |
| **Divination** | Magic | Ritualism, Calendar & Astronomy | faith & hardship | -30% poor harvests | Oracles, Omens |
| **Healing Magic** | Magic | Ritualism, Magic Stones, Herbal Medicine | faith & hardship, rare stones | -30% disease | Healers, Healing rituals |
| **Arcane Metallurgy** † | Magic | Magic Stones, Iron Working | rare ore | +10% ore | Starmetal, Arcane forges |
| **Despotism** ⚑ † | Society | Chiefdom, Writing, one of Bow & Arrow / Bronze Weapons | hunting, mining, rare ore | +20% building, -5% research | Warlords, Forced labour |
| **Monarchy** ⚑ † | Society | Chiefdom, Writing, Code of Laws, population 60 | building, living together, gathering food | +5% all gathering, -5% accidents | Kings and queens, Royal court |
| **Republic** ⚑ † | Society | Chiefdom, Writing, Code of Laws, one of Barter / Currency | meeting races, living together | +10% research, +25% learning from others | Senate, Elected magistrates |
| **Theocracy** ⚑ † | Society | Chiefdom, Writing, Priesthood | faith & hardship | -10% disease, +5% research | High priest, Temple rule |

## Feudal

| Technology | Branch | Needs | Learned by | Effects | Brings |
|---|---|---|---|---|---|
| **Feudalism** | Society | Code of Laws, one of Despotism / Monarchy / Theocracy, population 100 | living together, building | +10% food, +10% building | Lords and serfs, Manors |
| **Nobility & Vassals** | Society | Feudalism | living together | +5% all gathering | Dukes, counts and barons |
| **Guilds** | Society | Currency, Mortar & Arches | building, meeting races, living together | +10% all gathering | Craft guilds, Merchant guilds |
| **Monasteries & Scholars** | Society | Writing, Priesthood, Philosophy | faith & hardship, living together | +15% research | Monasteries, Libraries |
| **Chivalry** | Warfare | Feudalism, Mounted Warfare, Iron Weapons | hunting, living together | -5% accidents | Knights |
| **Castles** | Building | Fortifications, Feudalism | building | -20% accidents | Castles, Keeps |
| **Crop Rotation** | Food | The Plough, Calendar & Astronomy | gathering food | +20% food, -20% poor harvests | Three-field system |
| **Water & Wind Mills** | Building | The Plough, The Wheel & Carts, Carpentry | gathering food, building | +10% food, +10% building | Watermills, Windmills |
| **Selective Breeding** | Animals | Animal Husbandry, Crop Rotation | hunting, gathering food | +10% food, +10% hunting | Warhorses, Hardy livestock |
| **Steel & Blacksmithing** | Crafting | Iron Working, Mortar & Arches | mining | +15% ore, +5% all gathering | Steel, Blacksmiths |
| **Plate Armour** | Warfare | Steel & Blacksmithing, Iron Weapons | mining | -15% accidents | Plate armour |
| **Crossbows** | Warfare | Iron Weapons, Mathematics, Bow & Arrow | hunting | +10% hunting | Crossbowmen |
| **Navigation** | Exploration | Sailing, Calendar & Astronomy, Mathematics | exploring | +25% learning from others | Charts, Ocean-going ships |
| **Enchanting** | Magic | Arcane Metallurgy, Elemental Magic | rare stones, rare ore | +10% all gathering | Enchanted tools, Enchanted weapons |
| **Alchemy** | Magic | Elemental Magic, Writing, Pottery | rare stones, living together | -15% disease | Potions, Alchemists |
| **Warding Magic** | Magic | Enchanting, Fortifications | faith & hardship, rare stones | -20% accidents, -10% disease | Wards, Warded walls |
| **Arcane Orders** | Magic | Alchemy, Enchanting | rare stones, faith & hardship, living together | +20% research | Mage towers, Orders of wizards |
