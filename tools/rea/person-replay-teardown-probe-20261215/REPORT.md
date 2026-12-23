# Acceptation bornée — destruction complète des streams de replay

## Résultat vérifié

Le nouveau `tools/person_replay_teardown_x86_probe.py` exécute les instructions originales du constructeur, du producteur token55, du contrôleur/header, puis **le destructeur complet 0041c600**, sur les mêmes objets créés nativement. Contrairement au probe précédent, il ne remplace pas la destruction par trois appels directs au nettoyage de blocs.

Deux poisons indépendants (`a5`, `5a`), deux contrôles négatifs et les exécutions Python normale / `-O` passent. Les JSON sont identiques octet par octet :

`e9e0e71ed93ac63c53412e5911be50fecfa0af5f9e8a0151403ca5767917121b`

Chaque cas vérifie 128 événements ordonnés, dont 42 pour la destruction, ferme les trois handles synthétiques exactement une fois et restitue les quatre allocations : bloc principal, backend principal, puis les deux backends compagnons. Aucun service supplémentaire non résolu ne bloque ce chemin admis. Cela ne constitue pas une exécution Windows ni une validation en partie réelle.

Identité Game.exe imposée avant chaque exécution :

`6cfe1937feda98d97446ced1de190d81a18c351c61ce06b89a0eb928cb7d46b7`

SHA-256 du nouveau probe :

`5c2a4be72f454dfa9a4cf392e127fa5963db41c72b3401b435d80a775fb66a94`

## Chaîne observée

1. `004097aa → 0041c2a0` construit les trois wrappers/backends et écrit le header natif : token231 puis 128 octets nuls. Aucun backend, pointeur de liaison, header ou table de classification n'est injecté.
2. `0041cd50` ajoute token55 ; `0041d800 → 0041d8c0` consomme le header, dispatch les classes `[11,8]`, atteint EOF et termine. Les 130 octets et les assertions complètes du probe précédent sont conservés.
3. `0041c600`, avec owner+4 égal à zéro issu du constructeur, ferme successivement les wrappers +0c, +14, +1c par `007ce6b0`.
4. Chaque fermeture atteint `007f8c00`. L'appel original à InterlockedDecrement reçoit backend+8 ; la frontière injectée reproduit le passage 1→0. Les instructions originales choisissent alors slot+24 : `007f8dc0 → 007f90e0`. Le bloc principal est libéré, les champs +0c..+20 sont remis à zéro ; les compagnons sont vides.
5. Slot+0 de la vtable originale `00941a10` vaut `007f8d50`. L'appel reçoit le drapeau 1. Le destructeur concret `007f8d70` appelle `00815340` avec backend+28.
6. `00815340` charge le handle et atteint l'appel original **CloseHandle à 00815343**, IAT `00c69000`. Le backend de base `007f8bd0` restaure ensuite sa vtable `009419e0`, puis `007f8d50` appelle le free CRT `0086fece` sur l'allocation de 44 octets.
7. `007ce6b0` efface wrapper+4. Le destructeur du contrôleur termine avec `007ce670` dans l'ordre inverse +1c, +14, +0c. Ces trois chemins restaurent la vtable wrapper `00941260` et ne libèrent rien une seconde fois.

Le contrôleur lui-même n'est pas libéré : `0041c600` est son destructeur non-deleting. Aucune affirmation sur une enveloppe deleting du contrôleur.

## Assertions d'image complète et d'ordre

- Comparaison intégrale de l'arène de **0x6000 octets** après constructeur, ajout, contrôleur et destruction ; les octets non modifiés conservent le poison. Les images constructeur, contrôleur et finale sont conservées dans chaque cas.
- Avant d'injecter le free et son poison `dd`, comparaison des **44 octets de chaque backend** avec l'image attendue : vtable de base, chaînage nul, compteur nul, six champs de stream nuls, capacité512 et handle original. Ceci empêche le poison du free de masquer une remise à zéro manquante.
- Comparaison des **532 octets du bloc** avant free avec son image attendue ; instantanés pré-free conservés pour les quatre allocations.
- Comparaison intégrale de l'image manager de **0x200000 octets**, inchangée après contrôleur et destruction.
- Séquence exacte des entrées natives, décréments, nettoyage, CloseHandle, destructeur de base, free et finalisation inverse des wrappers ; receivers et arguments vérifiés. Les trois handles fermés doivent correspondre à leur ordre de création.
- Retour borné à 100000 instructions par invocation, ESP exact et restauration de FS:0 vérifiés ; écritures natives restreintes à arène, pile et scratch SEH.
- Exceptions explicites, jamais des `assert` supprimables sous `-O`.
- Ce sont des images complètes des régions déclarées, **pas** une équivalence de toute l'image PE, de la pile, des registres ou de la machine.

## Contrôles négatifs

Uniquement dans une copie en mémoire de l'image PE, jamais dans Game.exe :

| Mutation | Adresse | Rejet obligatoire observé |
|---|---|---|
| Vtable de base wrapper 00941260→00941264 | `007ce672` | `complete teardown arena` |
| Drapeau deleting 1→0 | `007f8c33` | `deleting destructor flag` |

Le second contrôle vérifie le contrat d'entrée du destructeur deleting, pas une exécution réussie du chemin flag0. Les cinq anciens contrôles négatifs du probe header ne sont pas relancés ici ; les assertions positives de construction/header/contrôleur sont conservées.

## Frontières Windows/CRT et limites précises

- `0086fed9` : allocations fixes dans une arène poisonnée ; aucun allocateur CRT réel.
- `0086fece` : contrôle de l'adresse allouée, unicité et image pré-free, puis poison `dd` ; pas de désallocation physique ni de comportement CRT/heap Windows.
- `0081532b`, IAT `00c68f0c` : CreateSemaphoreA `(NULL,1,1,NULL)` retourne les handles synthétiques `70000000..70000002`.
- `007f8be4`, IAT `00c68ea4` : InterlockedIncrement injecté, 0→1.
- `007f8c08`, IAT `00c68f10` : InterlockedDecrement injecté, 1→0 ; aucune atomicité réelle ni concurrence.
- `00815343`, IAT `00c69000` : CloseHandle injecté, succès BOOL=1 et nettoyage stdcall ; l'appelant original et son chargement d'argument s'exécutent, le noyau Windows non.
- Les quatre sites d'appels indirects Windows ci-dessus ont leurs octets vérifiés ; leurs noms IAT sont vérifiés dans le PE.
- Diagnostics `00403e45` : retour zéro sans effets. Manager getter `0040ae2a` : entité synthétique. Callbacks `00407a9a`, `00409aa7`, `0040bc5d`, `00401073` : retours zéro déclarés, sans gameplay.
- Owner/entité/pile relocalisés, pointeur manager `00aa1484`, FS=0 et sentinelle d'exception : fixtures explicites, pas un TEB Windows.
- Dépendances imposées : Unicorn2.1.4, pefile2024.8.26 ; environnement oracle existant, sans installation.
- Chemin mode0 / owner+4=0 uniquement. Non couverts : branche owner+4 nonzero, références restantes positives, sous-débordement, récursion backend+4 nonnull, remplacement de backend, erreurs d'allocation/sémaphore, exceptions, concurrence et session réelle.

## Sources conservées

AGENTS.md, section teardown du suivi stream, probe/report header, skill REA du dépôt frère et guides natif/Evidence lus. Réutilisation des dossiers retenus, sans nouvelle analyse globale ni modification Ghidra.

`retained-projections.json` conserve chemins, subjects, identités et résultats normalisés des dossiers existants ; ce n'est pas une nouvelle émission d'Evidence REA :

- controller destructor : `ev_f3505c595b940e38789273f31bfb9532f5aefe149dc9da7722617f7dc450c026`
- stream close : `ev_745363ce8b90603d786452037dfc2c8c39323f2221002bddc4bea65a9895f993`
- backend release : `ev_b0746c5dde0e51349c8c9e6624f19f384f407aa23496705213c2b69ba55fbc6d`
- stream destructor : `ev_c3b2066a831cf6c46979e41c2593461c78451f8768622281b44c7e783493192f`

Le probe impose les identités/SHA de ces dossiers et des quatre dossiers constructeur/open/bind/backend repris du probe précédent. Les quatre fichiers `*-disassembly.txt` corroborent les instructions originales du contrôleur, backend, wrapper et sémaphore ; ne pas les présenter comme des décompilations Ghidra supplémentaires.

## Reproduction

```sh
cd /home/bazzite/Documents/repos/OpenTPI
PY=/home/bazzite/tools/opentpi-oracle-venv/bin/python
OUT=tools/rea/person-replay-teardown-probe-20261215
$PY -B tools/person_replay_teardown_x86_probe.py > "$OUT/normal.json"
$PY -B -O tools/person_replay_teardown_x86_probe.py > "$OUT/optimized.json"
cmp "$OUT/normal.json" "$OUT/optimized.json"
sha256sum OGData/Game.exe tools/person_replay_teardown_x86_probe.py "$OUT/normal.json" "$OUT/optimized.json"
```

## Périmètre et incidents

Seuls nouveaux fichiers : `tools/person_replay_teardown_x86_probe.py` et ce répertoire d'évidence. Aucun fichier antérieur/production/docs modifié ; aucun staging, commit, Claude, lancement Godot, fenêtre ou accès9090. L'index était vide et reste vide.

Les aperçus read_file tronquent certaines longues chaînes JSON : une tentative de parsing a échoué ; les fichiers complets ont ensuite été parsés directement par Python et comparés. Les avertissements d'import de l'éditeur concernent son environnement, pas le venv oracle utilisé avec succès. Aucun blocage natif sur le chemin admis ; les services Windows/CRT réels restent explicitement hors preuve.

## Méthode réutilisable

Conserver les allocations créées par le constructeur jusqu'au destructeur complet. Vérifier l'image avant chaque free injecté pour que le poison de libération ne cache pas les écritures natives manquantes. Contrôler ensemble ordre de fermeture des handles, images pré-free, vtables de base, effacement des pointeurs et finalisation inverse des wrappers. Séparer exécution du callsite natif et réalisation effective du service Windows ; comparer normale/-O et des mutations ciblées avant de conclure.
