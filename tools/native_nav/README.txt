Depuis OpenTPI : python3 -B tools/native_nav/build.py
Ouvrir docs/native-nav.html. SQLite indépendant : tools/native_nav/navigation.sqlite.
SELECT caller,site FROM calls WHERE callee='0062d810';
SELECT * FROM refs WHERE addr='0062d810';
Modifier les fiches et les documents sources, jamais la page générée.
Snapshot initial : copie synchronisée OpenTP, noms comparés au relevé principal. Pour actualiser, projet fermé ou copie isolée :
~/tools/ghidra_12.1.4_PUBLIC/support/analyzeHeadless "$PWD" OpenTP -process Game.exe -noanalysis -readOnly -scriptPath "$PWD/tools/native_nav" -postScript ExportNav.java "$PWD/tools/native_nav/snapshot.tsv"
Vérifier le succès dans le journal puis reconstruire. Mentions = adresses ou noms exacts uniques avec underscore. Appels statiques internes uniquement. Les témoins r12 sont des pointeurs, pas les dossiers complets.
Parcours inverse depuis la racine : python3 -B tools/reverse_dependencies.py tools/native_nav/navigation.sqlite 00652860 --direction callers --depth 3
Pour descendre, remplacer callers par callees. Profondeur 1 à 6. Niveau 0 = racine. Un chemin minimal par adresse, pas tous les chemins possibles. Les sites correspondent à des appels statiques, pas à une trace jouée.
