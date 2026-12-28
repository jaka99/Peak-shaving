# Peak Shaving & Demand Control

Projekat iz predmeta **Napredni infrastrukturni sistemi** (tema 09).

Desktop aplikacija koja simulira upravljanje vršnom snagom u mikromreži AI data centra.
Mikromreža je radijalna: napaja se iz javne mreže preko jedne napojne tačke, a u njoj su
opterećenja, baterijski sistem (BESS) i lokalni agregat. Cilj je da snaga preuzeta iz mreže
ne pređe zadatu granicu, jer se po najvećem petnaestominutnom proseku plaća obračunska snaga.

## Šta aplikacija radi

- u svakom vremenskom koraku računa **tokove snaga** u mreži metodom sumiranja snaga
  (snage i gubici u vodovima, naponi čvorova, snaga na napojnoj tački);
- **kontroler sa pragom** prazni bateriju kada snaga pređe granicu, uključuje agregat kada
  baterija nije dovoljna, a puni bateriju kada ima mesta ispod granice;
- računa **obračunsku snagu** (najveći 15-min prosek) i **neto uštedu** u odnosu na slučaj
  bez upravljanja: ušteda na snazi + ušteda na energiji − trošak goriva agregata;
- prikazuje grafike (opterećenje i snaga iz mreže, stanje baterije i agregat, naponi, gubici)
  i tabele pokazatelja;
- poredi rezultate za više granica snage na istom profilu.

## Struktura

```
PeakShaving.sln
├── src/PeakShaving.Core              biblioteka sa celim proračunom (bez WPF-a)
│   ├── Models/                       profil, mreža, parametri, rezultati
│   ├── PowerFlow/                    tokovi snaga, metod sumiranja snaga
│   ├── Simulation/                   simulator, baterija, agregat, kontroler
│   ├── Economics/                    15-min proseci, obračunska snaga, neto ušteda
│   ├── Profiles/                     generator sintetičkih profila opterećenja
│   └── IO/                           čitanje CSV/JSON fajlova
├── src/PeakShaving.App               WPF aplikacija (MVVM, CommunityToolkit.Mvvm, ScottPlot)
├── tests/PeakShaving.Core.Tests      xUnit testovi proračuna i scenarija
├── tests/PeakShaving.App.Tests       xUnit testovi ViewModel-a
├── tools/PeakShaving.DataGenerator   konzolni alat koji pravi profile u data/profiles/
└── data/                             primer mreže, tarifa, profili i scenariji
```

Zavisnost ide samo u jednom smeru: `App` → `Core`. Sav proračun je u `Core`, pa se može
testirati bez prozora.

## Pokretanje

Potreban je .NET 10 SDK i Windows (WPF).

```
dotnet run --project src/PeakShaving.App
```

U Visual Studiju: `PeakShaving.App` → *Set as Startup Project* → F5.

U aplikaciji: **Učitaj scenario…** → izabrati fajl iz `data/scenarios/` → **Pokreni simulaciju**.
Parametri se mogu menjati pre svakog pokretanja.

Testovi:

```
dotnet test
```

Ponovno pravljenje profila (seed je fiksan, pa su profili uvek isti):

```
dotnet run --project tools/PeakShaving.DataGenerator
```

## Ulazni podaci

Mreža je u `data/network.json`. To je radijalna mreža 10 kV sa korenom i 5 čvorova. Za svaki
vod su zadati R i X, a za svaki čvor udeo u ukupnom opterećenju i cos φ.

Profili opterećenja su u `data/profiles/`, u CSV formatu sa kolonama `timestamp,load_kw` i
korakom od 15 minuta. Cena energije po satu za dvotarifni sistem je u `data/tariff-two-rate.csv`.

Scenariji su JSON fajlovi u `data/scenarios/`. Svaki sadrži putanje do mreže i profila, granicu
snage, parametre baterije i agregata i cene.

Brojevi u fajlovima koriste decimalnu tačku, nezavisno od podešavanja Windowsa.

## Scenariji

U svim scenarijima granica je 1150 kW, cena snage 1000 din/kW, cena energije 15 din/kWh i
cena goriva agregata 40 din/kWh.

1. **Tipičan dan sa umerenim vrhom.** Baterija sama pokriva vrh. Obračunska snaga pada sa
   1292,97 na 1150 kW, a neto ušteda je 142 654 din.
2. **Dan sa izraženim i dugim vrhom.** Baterija se isprazni do donje granice, pa ostatak
   preuzima agregat. Obračunska snaga pada sa 1508,31 na 1150 kW, a ušteda je 335 234 din.
3. **Nedovoljan kapacitet i snaga baterije.** Isti dan kao u scenariju 2, ali sa malom baterijom
   i malim agregatom, pa deo vrha ostaje nepokriven. Obračunska snaga je 1405,82 kW, a ušteda
   92 373 din.
4. **Mesec sa dva bliska vrha, dvotarifni sistem.** Baterija se između dva vrha razmaknuta 1 h
   ne napuni dovoljno, pa drugi vrh određuje obračunsku snagu celog meseca: 1223,86 kW umesto
   1348,66 kW. Ušteda je 122 275 din.
5. **Isti mesec za granice od 1100 do 1400 kW.** Najveća ušteda, 147 534 din, dobija se pri
   granici 1200 kW.
