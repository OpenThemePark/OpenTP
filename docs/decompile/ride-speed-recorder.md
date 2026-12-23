# Vitesse d’un véhicule : chemin vers l’enregistreur

Analyse statique, sans exécution du jeu. Avant de calculer la valeur +0x34, le chemin de mise à jour peut demander l’enregistrement de la valeur **brute**, pas du résultat interpolé.

- `006a6e29..41` transmet l’identifiant du véhicule à +0xe0 et le mot signé à +0xc0. Après filtrage, `0047c6bb..bf` passe zéro en troisième argument. Cela active `0047e535..37 → 00402658 → 0048dd90` avant l’écriture de +0x30 et +0x34.
- `0048dd99..a5` charge DX depuis objet+0x14 (pas l’indice de table), prépare ECX=`00a03c70` et appelle `00407469 → 0041cf40` avec `0x45`, l’identifiant interne et la valeur. Le haut de EDX n’est pas défini par le MOV DX ; seuls les deux octets bas sont transmis au flux.
- `0041cf40..4a` retourne si `[ECX+0x24] != 0` ou `[ECX] == 0`. Ainsi `00a03c94` est aussi un verrou de ce chemin : non nul, il permet de passer le filtre du bit 0x8000 dans `0047c690` mais empêche ici l’enregistrement. Son sens global demeure ouvert.
- Sinon, trois appels au slot virtuel +0x0c du sous-objet ECX+0x0c (`0041cf65`, `0041cf73`, `0041cf81`) présentent successivement 1, 2 et 2 octets : code, mot d’identifiant, mot de valeur, en ordre x86. `0041cf84..a2` masque les deux derniers champs pour la trace. `0041cfac` dépile 12 octets. Aucun résultat de ces trois appels virtuels n’est testé : `0041cf68` et `0041cf76` rechargent la table virtuelle, `0041cf84` prépare le diagnostic. La trace conserve le code entier (EBX), contrairement au flux. Le comportement interne du fournisseur sur écriture courte reste inconnu.

Il ne s’agit pas d’une preuve d’écriture physique, d’une lecture de +0x34 ou d’une identification de la caméra. Le trajet de relecture est détaillé ci-dessous.

## Relecture du code 0x45 : chemin statique vérifié

La table du constructeur classe **69 décimal** (0x45, pas 45 décimal) en classe 6 : `0041c3a3` charge 6, `0041c407` écrit à +0x148, soit +0x34 + 4 × 0x45. Voir aussi `tools/rea/person-replay-table-probe-20261215/REPORT.md` : ce test antérieur couvre l’initialisation, pas la relecture du code 0x45.

1. `0041ddd0` (r10 `ev_5f0de18da21346af6cb8c2db7bad98e0257a9087019646fe8435180f9cb88d78`) consulte la classe à `0041de0a`. Le saut à `0041de17` utilise la case `0041e568` (octets `77 e2 41 00`) vers `0041e277`.
2. Les appels virtuels `0041e282` et `0041e2a2` demandent chacun deux octets. Un retour différent de 2 arrête le traitement avec EAX nul, sans appel du gestionnaire. Les deux mots sont masqués par 0xffff à `0041e2c5..cb`.
3. Le code `0x3f` emprunte une autre branche. Pour `0x45`, `0041e2f3 → 0040454d → 0048ddc0` transmet l’identifiant puis la valeur. Le répartiteur renvoie 1 après retour du gestionnaire : cela ne prouve pas qu’un objet a changé.
4. `0048ddcb → 0040504c → 0047c690` reprend le filtre de la mise à jour des véhicules. **Après** cet appel, `0048ddd0..e6` recharge `00a14818[identifiant]` et, si non nul, pose le bit `0x8000` dans son premier DWORD, même si le filtre a ignoré une valeur identique. Ce bit bloque une prochaine modification via ce filtre lorsque `00a03c94` vaut zéro.

Limite : les appels directs `006a6e3c` et `006a9b75` étendent la vitesse avec signe ; la relecture la traite comme non signée. Il faudrait vérifier si le bit haut apparaît réellement. L’identité entre l’indice initial et le mot interne à +0x14 reste à prouver. Aucune exécution de ce trajet complet ni identification de la sortie visuelle ou sonore.

Contrôle PE : `objdump -s --start-address=0x41e568 --stop-address=0x41e56c OGData/Game.exe`, puis `objdump -d -Mintel` sur `0041e277..0041e30a` et `0048ddc0..0048dde6`.

## Émulation contrôlée du lecteur 0x45

`tools/token45_reader_x86.py` démarre à `0041e277`, classe déjà sélectionnée, et s’arrête aux épilogues. Les relais, `0048ddc0` et `0047c690` sont natifs. Flux, diagnostic et traitement `0047e520` sont simulés. L’indice du flux et la case préparée valent tous deux 7.

- Lecture courte du premier ou du second mot : retour 0, sans diagnostic ni gestionnaire.
- Six lectures de paires complètes : retour 1, même pour une case nulle (aucune écriture). Le cas normal et `0xffff` transmettent respectivement `0x5678` et **65535** à la frontière.
- Le doublon ne transmet rien mais le gestionnaire pose quand même `0x8000`. Si ce bit était déjà présent, la globale nulle bloque la transmission, la valeur 1 la permet. Dans les deux cas, une réécriture du DWORD est observée malgré sa valeur inchangée.

Reproduction : `set -o pipefail; ~/tools/opentpi-oracle-venv/bin/python -OB tools/token45_reader_x86.py OGData/Game.exe | cmp - tools/rea/token45-reader-x86-20261217-r1.json`. Même sortie avec `-B`. Le contrôle négatif exigeant une transmission dans `gate0` échoue. En complément, `tools/test_token45_payload.py` vérifie les six longueurs de préfixe de `45 07 00 78 56` depuis `0041ddd0` : lecture du code et saut natifs, arrêt aux épilogues. Le préfixe du constructeur `004097aa → 0041c2a0` est exécuté jusqu’à `0041c419` exclu sur le même objet, avec diagnostic simulé. Le test vérifie l’écriture de classe 6 à `0041c407` dans la table préremplie de `0xa5`. Seule la table virtuelle du flux est ensuite remplacée sur cet objet ; la classe n’est pas injectée. Seuls les cinq octets complets déclenchent le marquage. Un autre code est refusé par le banc de test avant exécution, pas par le jeu. Ces observations ne démontrent ni une vitesse négative produite en jeu ni la modification effective de la vitesse.

## Émission puis relecture 0x45 en mémoire

`tools/token45_writer_x86.py` exécute `0048dd90 → 00407469 → 0041cf40` et présente au lecteur les seuls octets acceptés par un flux synthétique. Le récepteur et les trois adresses sources sur pile sont vérifiés. `0048ddaa` est un RET simple (ESP initial +4), distinct du RET 12 interne. Les diagnostics et le traitement final `0047e520` restent simulés.

- Pour l’identifiant 7, `45 07 00 78 56` et `45 07 00 ff ff` sont relus avec succès. Une entrée `0xffffffff` produit donc 65535 à la frontière du traitement.
- Si l’une des trois écritures accepte un octet de moins, les trois demandes et le diagnostic ont toujours lieu. `45 07 78 56` et `45 07 00 78` échouent à la seconde lecture de mot. `07 00 78 56` n’a plus le code : le banc exclut cette trame, sans prétendre au rejet par le jeu.
- Les deux gardes testées empêchent toute demande et tout diagnostic. Le lecteur reçoit alors un flux vide. Chaque trame est isolée ; aucune conclusion sur une éventuelle désynchronisation en flux continu ou le stockage réel.

Contrôle négatif : ignorer la simulation des écritures courtes est détecté. Reproduction `set -o pipefail; ~/tools/opentpi-oracle-venv/bin/python -OB tools/token45_writer_x86.py OGData/Game.exe | cmp - tools/rea/token45-roundtrip-20261217-r1.json` ; identique avec `-B`.

## Relais de flux : erreur et compte partiel

Les fiches `0041c550` et `0041c580` distinguent les slots du wrapper (`0093a0f0` +8/+12) de ceux du backend (`00941a10` +4/+8). Vérification locale Unicorn : pour chaque relais, pointeur nul → `0xffffffff` ; avec le backend présent, arrêt à sa cible native, vérification du receveur et des deux arguments, injection de 1 pour une demande de 2 puis retour natif du relais → 1. Ce test isole les relais, sans attribuer à la cible un résultat imposé. Les entrées `007f8dd0` et `007f8ea0` sont confirmées par les tables du PE mais n’ont pas d’entrée propre dans l’inventaire épinglé.

## Conditions d’enchaînement des événements

Le contrôleur `0041d8c0` (r11 `ev_8c1d4e4a0e61a7212a60cd1a76b7b15cd5d465f6f725631a511ef040a7ad2604`) peut relire immédiatement sur le même objet. `0041db17 → 004049cb → 0041ddd0` : retour nul vers `0041db2c` ; sinon, si `[ESI+0x30]` vaut zéro, `0041db25` reboucle à `0041db05` sans réalignement explicite. Une valeur non nulle mène à `0041dbb4`. C’est une branche précise, pas une règle de tous les modes.

Côté émission, le slot `0093a0fc` vaut `0040704a → 0041c580`. Un backend absent donne `0xffffffff`, pas un nombre d’octets accepté. Le [test natif des blocs](person-replay-write-night-followup.md) établit séparément que `007f8ea0` peut renvoyer un compte partiel après échec d’allocation sans annuler les octets déjà copiés. Cela ne garantit pas la réussite de la demande suivante. Une concaténation synthétique après une écriture courte modélise donc une reprise possible, pas une corruption observée dans le jeu.

## Reprise après un échec isolé d’allocation

`tools/token45_block_retry_x86.py` réutilise le montage de `person_replay_write_x86_probe.py`. Deux appels à `0048dd90` partagent le même backend. Les écritures, l’allocation logique des blocs, le repositionnement, la relecture des octets et la libération logique sont natifs. Les services CRT, le diagnostic, l’état initial et la capacité de huit octets sont synthétiques. Le préfixe de quatre ou six octets ne sert qu’à choisir la frontière de bloc.

Les deux témoins sans échec rendent `45 07 00 00 56 45 07 00 34 12`. En refusant uniquement la deuxième allocation CRT, la demande suivante réessaie et réussit au même curseur 8, sans restaurer l’octet manquant. Préfixe 4 : retours `1,2,1 / 1,2,2`, reste `45 07 00 00 45 07 00 34 12`. Préfixe 6 : `1,1,2 / 1,2,2`, reste `45 07 00 56 45 07 00 34 12`. Dans les quatre cas, les deux diagnostics sont émis et les deux blocs libérés. Ce test ne décode pas les événements et n’établit pas la fréquence de cette panne en jeu.

Reproduire : `set -o pipefail; ~/tools/opentpi-oracle-venv/bin/python -OB tools/token45_block_retry_x86.py OGData/Game.exe | cmp - tools/rea/token45-block-retry-20261217-r1.json`. Identique avec `-B`. Le contrôle négatif imposant six écritures complètes est rejeté.

## Deux événements consécutifs : décalage reproduit

`tools/token45_sequence_x86.py` compare les octets du flux synthétique aux quatre relectures du backend mémoire natif ci-dessus et présente les octets de ce dernier au répartiteur. Les deux valeurs prévues sont `0x5600` et `0x1234`, indice 7. Le premier octet de valeur est volontairement nul pour que la perte de l’octet haut de l’indice ne change pas la case sélectionnée.

| Premier événement | Octets consommés | Argument transmis à 0047e520 | Reste |
|---|---|---|---|
| Complet | `45 07 00 00 56` | `0x5600` | `45 07 00 34 12` |
| Indice court | `45 07 00 56 45` | `0x4556` | `07 00 34 12` |
| Valeur courte | `45 07 00 00 45` | `0x4500` | `07 00 34 12` |

Le premier appel renvoie 1 dans les trois cas. Les deux cas courts consomment le code suivant comme octet haut de la valeur. Exiger une seconde trame intacte échoue. La seconde trame isolée est relue en contrôle, jamais le suffixe décalé. Seuls les octets passent entre environnements ; ni la poursuite effective du contrôleur ni l’effet final de la vitesse ne sont testés. Pas de constat de corruption sur une partie réelle.

Reproduire : `set -o pipefail; ~/tools/opentpi-oracle-venv/bin/python -OB tools/token45_sequence_x86.py OGData/Game.exe | cmp - tools/rea/token45-sequence-20261217-r1.json`. Identique avec `-B`.

## Suffixe 07 : le résultat ne suffit pas à connaître le curseur

`tools/token07_suffix_x86.py` reprend `07 00 34 12` du reçu de séquences, dans une nouvelle instance. Le préfixe du constructeur ne réécrit pas la case +0x50 du code 7. Deux valeurs initiales sont imposées séparément avant ce préfixe ; le flux et les diagnostics sont simulés. Le répartiteur `0041ddd0` est exécuté une seule fois.

- Case nulle : classe 0, saut `0041df77`, deux lectures supplémentaires d’un octet. Le code 7 ne correspond ni à 15 ni à 20, donc `0041dfe5 → 0041e52f`. Reste `12`.
- Case `0xa5a5a5a5` : branche hors plage `0041de11 → 0041e52f` dès le premier octet. Reste `00 34 12`.

Dans les deux cas, diagnostic puis `0041e541` fixe EAX à 1. Aucun gestionnaire métier appelé. Exiger zéro échoue. Ces hypothèses ne déterminent pas la classe effective en jeu. Pas de deuxième passage du contrôleur.

Reproduction : `set -o pipefail; ~/tools/opentpi-oracle-venv/bin/python -OB tools/token07_suffix_x86.py OGData/Game.exe | cmp - tools/rea/token07-suffix-20261217-r1.json`. Identique avec `-B`.

## Case 07 de l’objet global au chargement

Le PE place `00a03cc0` à +0x93cc0 dans `.data`, au-delà des octets du fichier (0x92000), dans la partie virtuelle (0x2f73a0) initialisée à zéro. Aucune entrée de relocalisation active ou d’import standard ne recouvre ce DWORD. `0041c250` sélectionne `00a03c70` ; l’appel à `004097aa` est à `0041c255`. En partant directement de l’image chargée, le préfixe jusqu’à `0041c419` exclu conserve la case 07 à zéro sans y écrire. Le contrôle négatif surveillant à sa place la case 69 détecte l’écriture de classe 6.

Le scénario à trois octets a donc un fondement pour cette instance **si aucune autre écriture n’intervient**. Le test ne déroule ni les autres initialiseurs, ni la suite du constructeur, ni le jeu jusqu’à la lecture. Il ne prouve pas que le code 7 soit valide. Reproduction : `set -o pipefail; ~/tools/opentpi-oracle-venv/bin/python -OB tools/token07_global_x86.py OGData/Game.exe | cmp - tools/rea/token07-global-20261217-r1.json`. Identique avec `-B`.

## Après les trois ouvertures de flux

Les reçus `tools/rea/person-replay-constructor-probe-20261215/{normal,optimized}.json` sont identiques. Dans les deux cas, `constructor.native_arena_writes` enregistre 31 écritures de classement, dont `[328,4,6]` pour 69, et aucune ne recoupe les octets 80 à 83 de l’objet. À la fin du constructeur complet, `constructor.arena_hex[160:168]` vaut encore `a5a5a5a5` ou `5a5a5a5a`, selon la valeur initiale. La mise à zéro `0041c44c` vise la pile, pas la table. Le test utilise un objet délocalisé et des allocations réussies. Il confirme la conservation, pas la valeur en partie réelle.

## Surveillance de la case 07 après construction

`tools/token07_watch_x86.py` instrumente les deux bancs existants sans modifier leurs assertions. Il surveille tout accès mémoire des instructions émulées recouvrant les quatre octets à +0x50, même une écriture ensuite annulée. Résultat : aucun accès sur les 16 cas de démarrage et les 18 cas du contrôleur (0, 1 ou 9 événements 55). À +0x24, le même crochet détecte respectivement 8 et 36 écritures. Déplacer la cible de +0x50 à +0x24 provoque bien un échec.

Il ne s’agit pas de 34 lectures du code 07. Le propriétaire est délocalisé, les deux bancs sont indépendants et les services injectés, dont le gestionnaire 55, ne reproduisent pas tous les effets du moteur. Les écritures éventuelles depuis ces services ou d’autres commandes ne sont pas exclues. Reproduction : `set -o pipefail; ~/tools/opentpi-oracle-venv/bin/python -OB tools/token07_watch_x86.py OGData/Game.exe | cmp - tools/rea/token07-watch-20261217-r1.json`. Identique avec `-B`.

## Contrôleur relié au traitement 55

`tools/token07_connected55_x86.py` reprend les 18 cas du contrôleur et remplace la réponse artificielle à `00409aa7` par les instructions du gestionnaire. Sur 60 passages, le test vérifie l’ordre `00409aa7 → 0048d490 → 00407e4b → 0041cd50 → 00403e4f → 004748c0`, puis la reprise à `0041de4e`. Il contrôle les indicateurs après traitement avant de simuler le retour de `004748c0`. Le corps de cette dernière fonction n’est testé que séparément.

Le contrôleur délocalisé et l’enregistreur global sont distincts. Aucune instruction observée ne touche +0x50 sur l’un ou l’autre ; les 60 lectures du verrou +0x24 de l’enregistreur sont vérifiées. Rétablir l’ancienne réponse au début du gestionnaire ou surveiller +0x24 à la place de +0x50 fait échouer le test. Le verrou est imposé et les services externes restent simulés. Ce lot renforce les mêmes 18 cas, il n’en ajoute pas 18 autres.

Reproduction : `set -o pipefail; ~/tools/opentpi-oracle-venv/bin/python -OB tools/token07_connected55_x86.py OGData/Game.exe | cmp - tools/rea/token07-connected55-20261217-r1.json`. Identique avec `-B`.

## Après le code 55 : consommation des bornes

Dans `0065e170` (r11 `ev_150ebbf12bedc08201b578b332ba1e39267813c1aa2db8e9745e3000b247bdb5`), les deux appels à `0040bc17 → 00473c90` copient les quatre DWORDs dans des emplacements différents. Par rapport à ESP après nettoyage, les sorties dans l’ordre des arguments sont `+1c/+30/+20/+24` à `0065f800` et `+20/+30/+24/+1c` à `0065fa3e`. Le premier site retire aussi cinq anciens arguments de la pile. Les comparaisons `JAE/JB` sont **non signées** et les bornes supérieures sont **exclues**. Les compteurs avancent d’une unité ; le premier axe varie le plus vite. Les entrées `(3,7,6,9)` donnent six passages, pas douze.

`tools/bounds_consumers_x86.py` exécute les deux sites sur neuf jeux de bornes synthétiques, dont égalité, inversion et valeurs proches de UINT32_MAX. Les corps de boucle sont sautés de `0065f836` à `0065f944` et de `0065fa74` à `0065fb7d` : on vérifie le parcours hors effets du corps, pas les opérations effectuées à chaque position. Un oracle inclusif échoue. Reproduction : `set -o pipefail; ~/tools/opentpi-oracle-venv/bin/python -OB tools/bounds_consumers_x86.py OGData/Game.exe | cmp - tools/rea/bounds-consumers-20261217-r1.json`. Identique avec `-B`.

## Les deux parcours lisent les cases du parc

Le calcul en `0065f836..0065f859` et `0065fa74..0065fa97` correspond à la section A de [ParkMap](subsystem-parkmap.md) : `[00aa1484] + 0x418 + 72 × ((128 × ligne + colonne + 1) & 0xffff)`. La première case commence à +0x460, après la sentinelle. Il ne s’agit pas de pixels. La borne haute est exclue, contrairement au premier résumé de `deleg_fd81de01` : les branches `JB` et le test négatif inclusif tranchent.

`tools/bounds_cells_x86.py` exécute les deux appels au lecteur de bornes, le calcul d’adresse et le premier filtre de drapeaux. Le prédicat `00473d60(colonne,ligne,0,0,0,0,0)` est simulé. S’il réussit, `0067eca0` teste le masque 0x40 du mot à +0x0e. Un bit présent écarte la case ; sinon on atteint `0040b109`, où le banc saute la suite. Sur carte synthétique : 8 scénarios, 18 positions, 8 tests du masque, 4 appels au filtre suivant. `(127,511)` est un contrôle artificiel du repli sur 16 bits, pas une position du parc. Pas de preuve de modification de la carte. Pas erroné de 64 octets rejeté.

Reproduction : `set -o pipefail; ~/tools/opentpi-oracle-venv/bin/python -OB tools/bounds_cells_x86.py OGData/Game.exe | cmp - tools/rea/bounds-cells-20261217-r1.json` ; identique avec `-B`.

## Hypothèse utilisateur : zone de travail d’un employé

Même grille, mais deux sources distinctes. `004748c0` prend le centre via nœud+0x100 puis +0xc/+0x10 et calcule une marge par `FSQRT` à `00474981`. Les [champs individuels](subsystem-research.md) à +0x24c, +0x250, +0x254, +0x258 sont au contraire lus par paires (colonne, ligne) dans `0062c490`, `0062c4e0`, `0062c510`. La chaîne [d’édition des patrouilles](subsystem-staff-activity-history.md) mentionne l’état 0x0c et la sortie `004d48e0`. Rien ne relie encore ces coins au calcul centré : ne pas assimiler les deux, ni supposer que le rectangle suffit à définir toutes les cases autorisées.

`tools/patrol_corners_x86.py` : (3,7) et (9,12) donnent les indices 900 et 1546 par les deux méthodes. `0062c540` sur conteneur vide remet (0,0) et (127,127), puis les mêmes lecteurs donnent 1 et 16384. L’ordre antérieurement documenté échoue. Objet synthétique ; ni sélection à la souris ni déplacement exécutés. Reproduire : `set -o pipefail; ~/tools/opentpi-oracle-venv/bin/python -OB tools/patrol_corners_x86.py OGData/Game.exe | cmp - tools/rea/patrol-corners-20261217-r1.json`. Identique avec `-B`.

### Déplacement du personnel : les deux coins sont inclus

`00609f70` appelle `00406a78 → 0062c610` à `0060a07d` puis, conditionnellement, à `0060a1f7`. Cette dernière boucle examine quatre destinations candidates. `0062c610` décode les 16 bits bas de l’indice, remet chaque paire de bornes dans l’ordre en registres, puis rejette seulement les valeurs strictement extérieures (`JL/JG`, `0062c653..661`). Les deux coins sont donc inclus, à la différence des parcours `0065e170`. Les champs stockent deux coins, pas des minima et maxima nécessairement triés.

`tools/patrol_contains_x86.py` exécute `0060a1ba` jusqu’à `0060a213` ou `0060a401` : 14 scénarios, 41 appels réels. Types 4–8 et 0x14, local `[ESP+2c]` nul : chaque rejet efface un WORD et décrémente EBP. Le dernier rejet peut épuiser la liste. Types 3 et 9 ou local non nul : contournement vérifié. Contrôle négatif exclusif rejeté. Entrées préparées, pas de calcul du local, choix final, éditeur ou marche réelle. Reproduction : `set -o pipefail; ~/tools/opentpi-oracle-venv/bin/python -OB tools/patrol_contains_x86.py OGData/Game.exe | cmp - tools/rea/patrol-contains-20261217-r1.json`. Identique avec `-B`.

### Hors zone : tentative de retour, pas garantie de retour

`0060a07d` teste la position courante (octets +5 et +7). Hors zone, `0060a088 → 0040af10 → 0062c720` tire deux coordonnées dans les bornes ordonnées inclusives, valide la grille et demande le type 1 (`0067f5b0`). La demande de trajet `0062c84e → 0062eb10` cible le centre de la case. Succès : sortie `0060a40c`. Après 30 essais infructueux, diagnostic `009d2ad8`, service `004071ee(30,0)` puis retour zéro : `0060a095` met le local +2c à 1. Le filtre des quatre candidats est alors évité si le flot rejoint `0060a1e1`. Ne pas confondre avec l’appel distinct à `0060a403` après épuisement des candidats.

`tools/patrol_return_x86.py` : six cas depuis `0060a01e`, type 4, local initial nul. Position dedans, acceptation aux essais 1/2/30, refus de tous les trajets ou cases de type 2 uniquement. RNG, trajet, diagnostic et service final simulés ; contrôle négatif à 29 rejeté. Reproduction : `set -o pipefail; ~/tools/opentpi-oracle-venv/bin/python -OB tools/patrol_return_x86.py OGData/Game.exe | cmp - tools/rea/patrol-return-20261217-r1.json`. Identique avec `-B`. Le souvenir utilisateur (repos, grève, dépose manuelle sur tâche) reste à confronter à la sélection des missions ; ce test ne déplace aucun agent.

### Dépose et recherche de travail

Les sites `004d555c` (case fournie après `00404782`) et `004d5736` (remise à la position précédente, octets +5/+7) convergent : `00408db9 → 006345c0 → 0040605f → 00629b20`. Le gestionnaire lit son WORD +0x1a4, retrouve l’employé dans `00aa18b0` au pas de 20 octets, puis efface cet identifiant au retour. Vérification Unicorn ponctuelle depuis `004d554a` et `004d56ef` sur gestionnaire 2 et employé 7 synthétiques : indices bas 2601 et 900 (3,7), même receveur et même retour `006345e0`. Retour de dépose simulé pour observer l’effacement. Ni clic réel, ni raccord continu au suffixe ci-dessous.

`00629b20` référence « Dropping staff member %d » à `00629b46`. Après une branche antérieure pouvant choisir l’état 7, le suffixe `00629bef` élargit la zone à `(0,0)–(127,127)` et ramène la longueur du vecteur +25c à zéro avant `0062d810`. Vérifié aux entrées `005da3d0` (mécanicien), `005d52a0` (agent d’entretien), `005d28c0` (jardinier). Les arguments employé et case empilés avant `00629c7f` sont consommés par `005dae10`, pas par le getter `0064e9a0`.

`tools/patrol_drop_x86.py` : 3 métiers × 4 rectangles. Après retour simulé, les coins initiaux sont réécrits avant `00624f70` seulement si le premier indice diffère de 1 **et** le second de 16384. Sinon, bornes globales dans ces essais, même avec un seul coin extrême. Contrôle négatif OR rejeté. Carte synthétique, liste du mécanicien vide, branche de dépose déjà choisie, arrêt avant reconstruction ou au retour. Ni sélection effective d’une tâche, ni persistance après la dépose démontrées. Reproduire : `set -o pipefail; ~/tools/opentpi-oracle-venv/bin/python -OB tools/patrol_drop_x86.py OGData/Game.exe | cmp - tools/rea/patrol-drop-20261217-r1.json`. Identique avec `-B`.

### Jardinier : réservation hors zone après dépose

Dans `tools/patrol_gardener_x86.py`, à position identique et pour une seule plante synthétique, comparer `0062d810` directement et `00629bef` qui élargit la zone avant ce même répartiteur. Le jardinier 7 et la plante 11 occupent la même case ; le point d’accès simulé est cette case. Avec la zone `(3,7)–(9,12)` et la case extérieure `(40,20)`, `005d28c0 → 005d2dc0 → 0062c6b0 → 006256a0` examine 42 positions et rejette la plante avant la demande de trajet. Après dépose, la zone globale court-circuite ce balayage et la demande atteint `0062eac0`.

Si le trajet est accepté, `005e3780` écrit l’identifiant 7 et le tick 1234 dans la plante (+72h/+74h) ; l’employé reçoit 11 à +5d8h, 0x1f à +1b4h et 15 à +20h. Si refusé, pas de réservation. La case intérieure `(3,7)` sert de témoin. Huit cas ; l’hypothèse de maintien du filtre après dépose est rejetée. Fatigue, service de portée, accès, réponse de trajet, diagnostic et `0060b3f0` simulés. Pas de marche, d’arrosage ni de retour observés. Reproduction : `set -o pipefail; ~/tools/opentpi-oracle-venv/bin/python -OB tools/patrol_gardener_x86.py OGData/Game.exe | cmp - tools/rea/patrol-gardener-20261217-r1.json`. Identique avec `-B`.

### Après la réservation : entrée en action et modification de la plante

`tools/patrol_water_x86.py` conserve la mémoire issue de la sélection après dépose, sans recréer la cible. Il appelle ensuite séparément `005d2a60` (pas de marche, de reprise du répartiteur précédent ni de restauration de zone). Sa table `005d2b68/005d2b4c` dirige `+1b4=0x1f` vers `005d2ac5 → 005d2c70` et `0x20` vers `005d2ace`, pas vers la copie `005d2d40`. Ne pas déduire ces phases des seuls libellés de l’interface. `005d0f90` écrit le champ distinct +20h.

Avec réponse de mouvement zéro et réservation toujours valable, le tick 1235 est mémorisé à +5d4h, +1b4h passe à 0x20 et +20h à 25. Pour une durée injectée de 5, `JBE` reporte la fin à égalité (1240). À 1241, `005d2b0c → 005e31b0` écrit 100.0 à plante+54h et efface +72h et +78h. +20h de l’employé passe à 3 avant la demande de remise à zéro `00628180(0)` où le banc s’arrête. Supprimer la réservation avant le premier tick provoque la demande sans traitement de plante. Quatre cas : deux positions (intérieure/extérieure), avec ou sans réservation conservée. Services d’entretien, de script et de notification simulés. Une attente de fin à égalité est rejetée. Reproduction : `set -o pipefail; ~/tools/opentpi-oracle-venv/bin/python -OB tools/patrol_water_x86.py OGData/Game.exe | cmp - tools/rea/patrol-water-20261217-r1.json`. Identique avec `-B`.

### Mécanicien : le voisin peut faire accepter une cible extérieure

`005da3d0` (r11 `ev_509df316562f663ae2586ace63032e4202abe5d2f5781284796f399e3e9f2c27`) enregistre le candidat à +5d8h **avant** le filtre `005da447 → 0062c6b0`. `005da454` annonce une panne avant toute réponse de trajet, et non après succès. La demande à `005da473 → 0062eac0` conserve l’indice de la cible +46h. Un échec produit ensuite le diagnostic `009ce804`.

`tools/patrol_mechanic_x86.py` : cible synthétique 1547 (10,12), zone (3,7)–(9,12), branche +42h nul. En recherche ordinaire, `0062583f` examine un voisin : case de type 1 à (9,12) acceptée, (11,12) refusée. Après le suffixe de dépose, la zone globale évite le test voisin. Six cas avec deux réponses de trajet ; hypothèse sans voisin rejetée. Fatigue, candidat, direction, voisin, diagnostic et trajet injectés. Ni choix autonome de la panne, ni réparation démontrés. Reproduire : `set -o pipefail; ~/tools/opentpi-oracle-venv/bin/python -OB tools/patrol_mechanic_x86.py OGData/Game.exe | cmp - tools/rea/patrol-mechanic-20261217-r1.json`. Identique avec `-B`.

### Direction du voisin : pas de recherche exhaustive

`tools/mechanic_direction_x86.py` exécute `0062c6b0` sur le même indice 1547, sans simuler la direction, le voisin ni le filtre. Cas +42h nul, `00b1a94c` nul. Si +0c est nul, `005d8150` décale le bit unique de +0d de quatre rangs vers le demi-octet opposé. Avec +0c valant 05h ou 50h et +0d désignant un des deux bits, le chemin `0067f7d0` puis `0062585e` garde l’autre bit. `005d92e0` sélectionne un seul vecteur ; les huit initialisations natives sont exécutées sans l’enregistrement CRT. À partir du masque 1 puis par doublement, les déplacements sont (0,−1), (1,−1), (1,0), (1,1), (0,1), (−1,1), (−1,0), (−1,−1).

Sur 24 scénarios synthétiques, seuls les voisins (9,12) et (9,11) de type 1 passent pour cette zone ; 3 admissions car (9,12) est testé par les deux chemins. L’hypothèse sans diagonale échoue. Pas de preuve de la génération de ces masques pour une attraction réelle. Reproduction : `set -o pipefail; ~/tools/opentpi-oracle-venv/bin/python -OB tools/mechanic_direction_x86.py OGData/Game.exe | cmp - tools/rea/mechanic-direction-20261217-r1.json`. Identique avec `-B`.

### Une écriture de direction pendant une recherche d’accès

Le suffixe de `005e9320` à `005e9582` reçoit les indices locaux +20h (case sélectionnée) et +4ch (référence). `005e95b9 → 0040a5b0 → 005e9230` classe le vecteur de la case sélectionnée vers la référence en huit secteurs. Un axe ne domine que si son amplitude dépasse strictement deux fois l’autre ; à égalité, la direction reste diagonale. Deux points confondus donnent 0x80 dans cet essai. La routine écrit le masque à +0x0d de la case sélectionnée via `005e95da → 0040a9f2 → 0065cba0` avant de rendre son indice. L’indice nul évite l’écriture. Cette observation ne prouve ni une orientation fixée à la construction, ni une lecture ultérieure de cette même case par le mécanicien.

`tools/tile_direction_write_x86.py` vérifie 49 paires synthétiques autour de (10,12), une absence de sélection, les 72 octets de la case et la relecture via `00408779 → 0065cc40`. Contrôle négatif ≥ rejeté. Reproduction : `set -o pipefail; ~/tools/opentpi-oracle-venv/bin/python -OB tools/tile_direction_write_x86.py OGData/Game.exe | cmp - tools/rea/tile-direction-write-20261217-r1.json`. Identique avec `-B`.

### Comment la case d’accès est choisie

`tools/access_choice_x86.py` exécute `005e9320` de l’entrée au retour, sans remplacer ses appels. Configuration en cache, décalage de configuration nul, carte et dimensions synthétiques. Le premier argument est la sortie ; le deuxième est l’indice de référence pour la distance. Pour chaque position de l’emprise, `005e9486..005e9533` teste les quatre voisins dans l’ordre ligne +1, colonne +1, ligne −1, colonne −1. Seul le type 1 est admissible (`005e94be`). Les positions peuvent être revisitées. Le score est la somme des carrés des écarts de colonne et de ligne ; `JAE` à `005e9507` conserve la première égalité. Ce n’est pas une longueur de trajet. `+20h` local reçoit le voisin gagnant, `+4ch` la position de l’emprise qui l’a produit, et non le deuxième argument. Le masque écrit pointe du voisin vers cette position. L’absence de candidat donne zéro, sans écriture de direction.

40 scénarios (1×1 et 2×3, quatre rotations, cinq configurations) : 560 consultations. L’ordre inverse à égalité échoue. Pour une seule position, la référence sur place et quatre voisins admissibles, 2601 choisit 2729 ; retirer ce voisin donne 2602. À distinguer des huit directions de `005d92e0` : ce sélecteur n’essaie pas les diagonales. Aucune conclusion sur la fréquence de ces configurations en partie. Reproduction : `set -o pipefail; ~/tools/opentpi-oracle-venv/bin/python -OB tools/access_choice_x86.py OGData/Game.exe | cmp - tools/rea/access-choice-20261217-r1.json`. Identique avec `-B`.

### Mécanicien : départ tournant de la recherche

`005daad0` distingue le curseur du receveur (+14h), le lien des candidats (+14h sur un autre objet) et le mécanicien résolu par le deuxième argument. Pas de preuve d’une chaîne de mécaniciens. Sur une liste 11 → 12 → 0 à `ParkMap+1eab88h`, curseur nul ou absent : visites 11,12. Curseur 11 : visites 12,11. Curseur 12 : successeur nul, résultat zéro immédiat et curseur remis à zéro (`005dab46..005daba2`). Le bouclage en cours de parcours est distinct (`005dabc2`).

`tools/mechanic_cursor_x86.py` : 20 scénarios, candidats synthétiques +a0h=1, réponse de `0062b7d0(1)` injectée à zéro. Dans cette branche, +72h non nul exclut le candidat même pour l’ID du mécanicien. Le plus proche gagne, à égalité le premier visité (`005dad0c`), donc pas forcément le plus petit ID. Ordre inverse rejeté. Ni la cause de panne ni les autres catégories ne sont établies. Reproduire : `set -o pipefail; ~/tools/opentpi-oracle-venv/bin/python -OB tools/mechanic_cursor_x86.py OGData/Game.exe | cmp - tools/rea/mechanic-cursor-20261217-r1.json`. Identique avec `-B`.

### Deux candidats à distance égale : la sélection précède le contrôle de zone

`tools/mechanic_zone_choice_x86.py` relie `0062d810 → 005da3d0 → 005daad0` au filtre `0062c6b0`, direction et voisin natifs. Mécanicien (9,12), zone (3,7)–(9,12), objets synthétiques +a0h=1 : 11 en (10,12), 12 en (8,12). À curseur nul, 11 est publié avant le filtre ; avec voisin (11,12) le contrôle échoue malgré 12 intérieur. À curseur 11, 12 passe en premier et le trajet est demandé. Réserver 11 à l’ID 7 fait aussi choisir 12. Changer seulement le masque de 11 de 64 à 4 oriente vers (9,12) et autorise la demande de trajet pour 11. Huit cas, deux réponses de trajet ; le modèle privilégiant systématiquement la cible intérieure est rejeté. Arrêt à `005da537` ou `005da480`, la suite est contrôlée séparément ci-dessous. Fatigue, service employé, diagnostic et trajet injectés. Reproduire : `set -o pipefail; ~/tools/opentpi-oracle-venv/bin/python -OB tools/mechanic_zone_choice_x86.py OGData/Game.exe | cmp - tools/rea/mechanic-zone-choice-20261217-r1.json`. Identique avec `-B`.

### Après refus : une destination aléatoire plutôt qu’un second choix immédiat

`005da537 → 005da539 → 0040baa0 → 00609f70` demande un déplacement au même employé. Si la réponse est non nulle, `005da546` demande l’état 1 ; sinon, diagnostic `009ce7cc` puis demande 0 à `005da564`. Les deux appels passent par `005da150 → 00628180`. `tools/mechanic_zone_choice_x86.py OGData/Game.exe --fallback` vérifie six cas (refus de zone ou trajet refusé pour 11 ou 12, deux réponses de mouvement) jusqu’au retour `0062d85d`, sans seconde sélection. `+5d8` garde la cible dans ce banc ; mouvement et application de l’état simulés, donc ni persistance réelle ni délai du prochain essai établis. Reçu `tools/rea/mechanic-fallback-20261218-r1.json`, identique en `-B/-OB`.

### Après refus : application effective de l’état dans le banc

`tools/mechanic_zone_choice_x86.py OGData/Game.exe --state` conserve le trajet et le mouvement aléatoire simulés mais exécute `00628180` jusqu’au retour `0062d85d`. Douze cas : trois refus, mouvement accepté/refusé, état antérieur 0/1. Pour le mouvement accepté, le test de `0062d650` est négatif ici (seuil synthétique `00a02294=0`, +238h=50.0). `+14h` non nul : `005d0f90` inscrit 15 à +20h, +1b4h reçoit 1 à `006285cd`, +23ch reste intact. Le cas alternatif `00628238` peut demander l’état 2 : ne pas généraliser.

Mouvement refusé : `006281fe` compare l’ancien état à 1. Dans ce cas seulement, +23ch reçoit le tick de carte 1234 ; sinon zéro. `0060b3f0(0)` copie le premier mot de `009cfb20` à +d6h, `0060b6e0` fait inscrire 3 à +20h, puis +1b4h reçoit 0. La cible +5d8h reste présente dans les deux branches sans démontrer une réservation. Le contrôle suivant établit son rôle dans la relance. Reçu `tools/rea/mechanic-state-20261218-r1.json`, `-B/-OB` identiques ; l’hypothèse d’une datation inconditionnelle échoue.

### Inactivité : seuil de relance du travail

`005da283` (état 0) → `005da309` → `005da32c → 0040ae52 → 0062ca10`. Ce contrôle est commun à plusieurs métiers, pas une fin de recherche scientifique. `0062ca43..57` compare le tick non signé de carte à `(+23ch − trunc((1 − uint32(+210h) / int32[00a02260]) × −50)) mod 2³²`. Division flottante, conversion x87 par `0086fab0`, constantes 1.0 et −50.0. Pour les rapports testés de 0 à 1, l’ajustement ajoute de 50 à 0 ticks. L’égalité ne déclenche rien ; au-delà, appel `0062ca5b → 0040c5ea → 0062d810`. Les noms historiques du diviseur divergent ; pas de conclusion sur sa valeur réelle.

`tools/mechanic_zone_choice_x86.py OGData/Game.exe --retry` conserve la mémoire après refus et état 0. 38 contrôles indépendants : reprise manuelle au dispatch du mécanicien, tirage injecté 1, diviseur 100, arrêt au retour ou à l’entrée du travail. Après 1 → 0 au tick 1234, avec +210h=50 : 1259 refusé, 1260 accepté. Après 0 → 0 la base est zéro : à 1234, le seuil est déjà dépassé. Les ticks de frontière sont imposés, pas une chronologie jouée. Aucun délai en secondes ni fréquence d’appel établis. Reçu `tools/rea/mechanic-retry-20261218-r1.json` identique en `-B/-OB`, contrôle ≥ rejeté.

### Ne pas confondre le contrôle après travail avec la relance

Revue statique de `0062d85d → 0062d866` : l’octet bas du flottant +234h converti en entier est comparé à la moitié signée de `00a022cc` tronquée vers zéro. Si supérieur ou égal, retour `0062d952`. Sinon `00402b7b → 0062b010` convertit l’état en catégorie (tables `0062b09c/0062b078`, 0 → 0, 1 → 1) : seules les catégories 2 ou 7 poursuivent vers `0062d8a7`. Pour 0 et 1, retour également. Pas de lecture du tick ni de +23ch dans cette décision. Elle ne démontre aucun délai de nouvelle recherche. Distinct du test d’inactivité `0062ca10`.

### Salaire et expérience : deux entrées séparées

Le constructeur de mécanicien passe par `005d9b8c → 00401d66 → 00626190`. `006261c0..006261eb` écrit les arguments locaux +28h et +2ch respectivement à +214h et +210h. Le premier alimente la dépense et le cumul mensuels à `006265de..00626617` ; le second est le champ d’expérience identifié dans `subsystem-peep.md`, borné notamment à `00629731..0062974c`. Le seuil `0062ca10` n’utilise pas le salaire +214h.

`tools/mechanic_zone_choice_x86.py OGData/Game.exe --ratio` exécute seulement ces écritures du constructeur avant le banc de refus, puis reprend l’état inactif sur la même mémoire. Deux salaires (20, 80), cinq valeurs du champ +210h (0,25,50,75,100), diviseur imposé 100 : seuils identiques pour les deux salaires (1284,1271,1259,1246,1234). 38 contrôles, inversion rejetée. Pas de génération de candidat ni de chargement des constantes. Reçu `tools/rea/mechanic-ratio-20261218-r1.json`, `-B/-OB` identiques.

### Formation : deux plafonnements distincts

`006287a0` soustrait 4 à l’état. Pour 8 (TRAINING), les tables `00628b10/00628adc` mènent à `00628961 → 0040ae9d → 0062aa50` (r11 `ev_ab437231c7a1e77c5a702d49419839ed9985584d963dadc43b4f17b3eed33d61`). Le compteur +224h progresse de `00a022b4` ; sous `00a022b8` il revient sans gain. À égalité, +220h est transféré à +218h et +220h/+224h sont effacés. Après les services sautés, +234h reçoit 100.0, l’expérience reçoit `00a022ac` en plus puis un supplément proportionnel au cumul (table `00a0242c`, indice +244h, pas 36). Sur les petites valeurs positives du banc, le pourcentage est tronqué. `0062ab2e` autorise le maximum lui-même avant la demande de travail.

En revanche, le suffixe `00629731` de `00629650` reçoit ici le gain dans EAX ; à égalité ou au-dessus il écrit le plafond moins un (`00629747..4c`). Avec 95 + 5 et plafond fictif 100 : 99 contre 100. `tools/staff_experience_caps_x86.py` : 20 cas, salaire inchangé, hypothèse de plafonds identiques rejetée. Ne pas extrapoler à tout gain hors formation. Notification, `0062ab90` et appel `0062ab36` sautés ; arrêt à l’entrée du travail. Reçu `tools/rea/staff-experience-caps-20261218-r1.json` identique en `-B/-OB`.

### Expérience quotidienne : travail et recherche avant l’historique

Le message journalier 0x0b passe par `006265c0 → 00626626 → 0040cee6 → 00628ca0` (r11 `ev_bffdb7f32e4a5ea8242330fb41bb4c2b4f4840fc228b044b533db75e0c7f8ec4`). `00628cbd → 00406da7 → 00629650` précède le contrôle de +26ch et la mise en historique `0062662d → 0062d1a0`. La fraction stockée en simple précision est (travail + recherche) / total des sept compteurs. Les autres activités ne contribuent qu’au dénominateur. Pour les valeurs positives testées, le taux du métier multiplié par cette fraction est tronqué. Si ce premier gain est non nul, la contribution de `00a02428 + 36 × indice` pondérée par la même fraction peut s’ajouter. Les types 5 et 20 utilisent la même adresse de taux. Le plafond moins un s’applique même sans gain : 100 → 99 sur patrouille seule avec plafond fictif 100.

`tools/staff_work_gain_x86.py` : 72 cas, six types, sept compteurs isolés puis mélanges et limites. Contrôle négatif ignorant la recherche rejeté. Compteurs, taux, diviseur non nul et réponse du message synthétiques ; +26ch nul. Arrêt à l’entrée de l’historique, pas de journée jouée. Reçu `tools/rea/staff-work-gain-20261218-r1.json`, identique en `-B/-OB`.

### Valeur distribuée et valeur en mémoire

`OGData/Data/levels/Standard.sam:518` donne `AllStaffConstants.MaxExperience` = 100000. Dans le PE épinglé, le nom `MaxExperience` est à `00999568` (enregistrement `00999564`), `AllStaffConstants` à `00999acc` (enregistrement `00999ac8`), pas observé 60 octets. Ces noms et l’interprétation du champ +210h concordent avec `subsystem-peep.md`, mais ne démontrent pas le transfert par le chargeur vers `00a02260` ni la valeur finale d’une partie. La construction de la table est désormais vérifiée séparément : `0041b320` installe `0093a048` sur `00a01a60`, puis `00418f60` énumère 588 descripteurs via `0041b350` (base `009966c0`, pas 60). `0041b380` fournit le stockage à partir de `00a01a68`. Chaque liaison occupe 12 octets ; `004190d7` inscrit la destination. Le descripteur 199 `MaxExperience` pointe bien vers `00a02260`. `tools/staff_sam_binding_x86.py` contrôle les 26 destinations consécutives et la fermeture du groupe (222), avec deux adresses d’allocation simulées. La destination voisine erronée `00a02264` est rejetée. Reçu `tools/rea/staff-sam-binding-20261218-r1.json` identique en `-B/-OB`. Arrêt avant `00419108` : pas de lecture du SAM ni de preuve de la valeur finale en partie.

### Lecture de la ligne originale par le parseur natif

`00419b20` termine son tampon par zéro puis appelle `0040a5ce → 00419cd0` à `00419baf` (r11 `ev_2b609e57e989cf7d5b92e21de0533bc41e761b9784362ff95ae034e0097e8778`). `tools/staff_sam_value_x86.py` reprend la mémoire de la table native, injecte la ligne exacte extraite du SAM épinglé, CRLF compris, et appelle ce relais avec option 1, sans réinitialisation des valeurs. Le parseur retourne 1 et `0041a256` écrit une seule fois quatre octets à `00a02260` : 100000 ; une copie modifiée en mémoire donne 76543. Voisins empoisonnés intacts. Attente erronée 99999 rejetée. Ni ouverture de fichier, ni ordre de surcharge, ni partie réelle. `set -o pipefail; ~/tools/opentpi-oracle-venv/bin/python -OB tools/staff_sam_value_x86.py OGData/Game.exe OGData/Data/levels/Standard.sam | cmp - tools/rea/staff-sam-value-20261218-r1.json`. Identique en `-B`.

### Ordre des appels de chargement (statique)

Entrée `00648070`, pas `00648360` (r11 `ev_ac5ccc00cc37f8fbe213e7707fb311b4bf2ef4aefa1c63bf4502da78f90381ba`). Le chemin standard appelle `00402b1c → 00419b20` sur `00a01a60` avec `data\levels\Standard.sam` et option **0** à `00648207`, puis un nom construit avec `%s\%s` et `Standard.sam` avec option **1** à `0064823e` ; `006482a8` est conditionnel (`%s\%s%s`, option 1). Autre branche : `online_Standard.sam` à `006481b0` puis `006481e7`. `00419cdc` saute la réinitialisation pour l’option non nulle. L’essai de ligne option 1 ne reproduit donc pas à lui seul le premier chargement. Les chemins effectivement présents et leur contenu restent à contrôler.

## Distinguer les contrôles avant les deux boucles

`0040aaf6 → 006742c0` compare un argument au DWORD `00b20024`. Le premier chemin teste `0x15` à `0065f68f` et exige aussi l’octet nul à `00b13729` ; le second teste `0x16` à `0065f979` et `0065fa24` écarte le parcours si `00b17ea5` est nul. Les appels antérieurs à `0040679e → 0067f340` utilisent respectivement `0x115` et `0x116` et des coordonnées locales. Ce ne sont pas les quatre sorties de `00473c90`, lues ensuite.

`0067f340` utilise `00407b67 → 005d7260`, vérification signée de grille (voir fiche). Contrôle Unicorn indépendant sur le produit cartésien de `{INT32_MIN, −1, 0, 127, 128, INT32_MAX}` : quatre couples admis sur 36. Cela ne démontre pas à lui seul les unités des deux boucles suivantes et ne garantit pas que leurs positions soient filtrées par ce même test.

## Deux gestionnaires, un même format (r11)

Le code 0x45 a son propre dossier `0048ddc0` (`ev_fec0f8b2a563873e1d7564294a64f3457e2054e6179af3dadf33765f4aaa5466`). Le code 0x3f partage les deux lectures mais pas leur usage : `0041e311 → 004020d6 → 0048d7b0` traite successivement les deux mots via `00481120`, publie chaque résultat à `00a255b0` et appelle `00487270(1)` après chaque publication (`ev_30f81b9a481b7e267328adbad25f4256ebf4a8937d6833dc6b5f8a0174706efe`). La classe de lecture ne définit donc pas le sens des deux champs. Source : `tools/rea/token45-class6-20261217-r1-evidence/evidence.json`, analyse statique uniquement.

## Pourquoi le code 0x3f n’est pas un deuxième réglage de vitesse

**Correction du pseudocode** — le témoin `00481120` (`ev_6877358d36e5bab41492195a491c72f64d9c4c2f4d8b36bdaff091c27cece770`) montre une boucle vide et un retour `void`. Les instructions et les deux usages de EAX imposent une lecture différente :

- `0048d7ba` et `0048d7de` masquent séparément les deux paramètres à 16 bits. Chaque fois, la base passée est `B = [00a14c34] + 0x3c` ; le global est relu entre les deux appels. Les sites `0048d7c4` et `0048d7e9` passent par `00404bb0 → 00481120`.
- `0048112b` charge `EAX = [B+0x18]`, donc la tête à +0x54 de l’objet. Pour un indice nul, `00481130` saute directement au retour. Pour n positif, `00481133..37` suit n liens `+0x64`. Aucun contrôle local de fin de chaîne. Ce sont des positions à partir de zéro, pas deux mesures de vitesse.
- `0048d7cb` puis `0048d7f0` publient effectivement EAX dans `00a255b0`. Chacun des deux appels suivants (`0048d7d0`, `0048d7f5`) passe par `00407590 → 00487270` avec argument 1. La première publication peut donc avoir un effet avant la seconde.

**Limite d’attribution** — `00487270` (`ev_36abacf39cb5701b27b4abc9534ff480679f9b6e40500ef51ee7bda2a79f0890`) lit bien un flottant `+0x34` à `004874a3` et le copie vers `[00a14c34]+0x118` à `004874ac`. Mais son pointeur source provient de la recherche indexée à `0048749b`. Rien ici ne prouve que cette adresse soit celle écrite par `0047e520`. Les listes ont des décalages communs, pas une identité d’objet démontrée.

Vérification statique : `objdump -d -Mintel --start-address=0x481120 --stop-address=0x48113a OGData/Game.exe`, puis mêmes options sur `0048d7b0..0048d7fd` et `00487479..004874ac`. Aucun scénario du jeu exécuté pour cette conclusion.

## Validation x86 contrôlée du gestionnaire 0x3f

`tools/token3f_nodes_x86.py` exécute `0048d7b0`, les deux relais et `00481120` sur les octets du PE épinglé. Deux chaînes synthétiques non contiguës, chacune à trois nœuds, fournissent quatre positions (0 à 2 puis le lien nul à 3). Les moitiés hautes des deux arguments sont empoisonnées. Le seul appel simulé est `00487270(1)` ; dans 16 cas sur 32, cette frontière remplace le propriétaire après la première publication.

Les 64 publications à `00a255b0`, les lectures ordonnées et le retour de pile concordent. Dans 14 scénarios, au moins une sélection publie zéro ; la frontière est tout de même appelée. Le contrôle négatif qui impose le premier propriétaire aux deux sélections échoue dès `(0,0, remplacement)`. Cela confirme la relecture du propriétaire et l’usage d’EAX, pas un changement de propriétaire réel, la sécurité des indices au-delà du lien nul, le lecteur de flux ou le comportement visuel.

Reproduction depuis la racine : `set -o pipefail; ~/tools/opentpi-oracle-venv/bin/python -B tools/token3f_nodes_x86.py | cmp - tools/rea/token3f-nodes-20261217-r1.json`. Résultat identique en `-OB`.

## Origine de la paire 0x3f : sélection en deux temps (statique)

Le libellé historique `Camera_Ride_Dismount` de `subsystem-camera.md` est une hypothèse. Il ne décrit pas toutes les branches de `00487270` :

- Sans propriétaire `[00a14c34]` ou si son DWORD +0x40 est nul, retour immédiat (`00487276..8a`).
- Si le bit `0x80` de `00a25634` est absent, `00487690..bc` mémorise la sélection `[00a255b0]` dans `00a257c0`. Si elle est non nulle, la routine la copie aussi dans `00a25514`, met `00a19428` à 1 et ajoute les bits `0xa0`. Ce chemin ne demande aucun enregistrement.
- Si le bit est présent, une sélection nulle fait sortir la routine. Si elle est identique à la précédente et que le bit `0x02` à `[[sélection+0x100]+4]` est actif, `004872d0` annule EBP. Après les opérations intermédiaires, `00487337..39` mène alors à `00487676` : le bit `0x80` est retiré et `00a257c0` est remis à zéro, sans demande de code `0x3f`.
- Quand la branche de publication est atteinte, `0048733f..54` transmet au même enregistreur `0041cf40` le code `0x3f`, puis les mots à +0 du nœud mémorisé et du nœud courant, dans cet ordre. Il s’agit d’une demande, pas d’une écriture garantie : les gardes de l’enregistreur restent applicables.

Le lecteur utilise les deux mots comme positions. Cela ne démontre ni que chaque mot de nœud égale toujours sa position, ni que deux appels depuis la relecture commencent toujours avec le bit `0x80` à zéro. Le test des 32 cas ci-dessus remplace `00487270` et ne couvre donc pas ces branches. Vérification : `objdump -d -Mintel --start-address=0x487270 --stop-address=0x4876c4 OGData/Game.exe` et témoin `00487270` cité plus haut.

## Quand le numéro correspond-il à la position ?

`00489dd0` (fiche `../function-cards/00489dd0.json`) numérote à partir de zéro si le premier nœud fourni n’a pas de précédent. Sinon il poursuit la numérotation du précédent. L’écriture entière à `00489df7` est distincte de la conversion flottante à `00489dfa`. À `004734f5..fb` l’appel est conditionnel : la présence de la routine ne garantit pas son exécution.

La suppression `0048a480` (r11 `ev_bd3ac45722743e5b429d212e62d5490d07c83e809cb235862b5e5752116d1410`) relie les voisins à `0048a4f4..50b`, corrige la tête du propriétaire à +0x54 si nécessaire (`0048a50e..16`), puis renumérote directement à partir du suivant (`0048a5e5..0048a611`, sans appel à `00489dd0`). Un nouveau premier élément repart donc de zéro ; après une suppression interne, le suffixe reprend au numéro du précédent plus un.

**Conclusion conditionnelle pour 0x3f.** Sur une liste correctement numérotée, de même ordre à la relecture et pour des positions représentables sur 16 bits, les mots enregistrés désignent les positions attendues par `00481120`. Exemple limite : la position 65536 aurait le même mot bas que zéro. Aucune preuve que cette taille soit atteinte, que tous les producteurs maintiennent l’invariant ou que l’ordre reste stable. Analyse statique, distincte du test du lecteur sur chaîne synthétique.

## Renumérotation contrôlée sur 32 bits

`tools/token3f_renumber_x86.py` compare la routine `00489dd0` et le bloc `0048a5e5..0048a613` (fin exclue) sur cinq entrées : suffixe vide, puis trois nœuds non contigus sans précédent ou après 7, 65534 et 4294967294. Les deux chemins donnent respectivement aucune écriture, puis `0/1/2`, `8/9/10`, `65535/65536/65537` et `4294967295/0/1`. Les 48 écritures ordonnées (entier +0 et flottant +0x6c, x87 0x037f) et la mémoire entière des objets concordent. Un compteur attendu tronqué à 16 bits échoue après 65535. Les liens sont préparés : ni la suppression entière ni la présence de chaînes aussi longues en jeu ne sont démontrées.

Reproduction : `set -o pipefail; ~/tools/opentpi-oracle-venv/bin/python -OB tools/token3f_renumber_x86.py OGData/Game.exe | cmp - tools/rea/token3f-renumber-x86-20261217-r1.json`. Identique avec `-B`.

## Témoins r10

- `0047e520` : `ev_e171e8cdef8efa0651804741d54d93e73b491cb1e8783890f85f6b5db056ff7c`
- `0048dd90` : `ev_bb32f1302fe4a46ec4a5e48d9ca519947a524b0833ff0fc71c2e2174ce5bf0e4`
- `0041cf40` : `ev_4b77ddd5f1922bf715fc6a0770be220c0d23979969771b74680bf50f604fedca`

Contrôle des arguments : `objdump -d -Mintel --start-address=0x41cf40 --stop-address=0x41cfaf OGData/Game.exe`. Le prototype à un argument du pseudocode est incomplet ; les trois emplacements de pile sont vérifiables dans les instructions.
