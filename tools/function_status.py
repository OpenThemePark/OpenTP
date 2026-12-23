#!/usr/bin/env python3
"""Rapport de compréhension des fonctions à partir de fiches et preuves locales."""
import argparse
import json
import re
from pathlib import Path

FIELDS={"address","evidence_id","name","role","callers","inputs","outputs","effects","unknowns","status","review"}
TEXT_FIELDS=("name","role","callers","inputs","outputs","effects")
ADDR=re.compile(r"[0-9a-f]{8}\Z")

def _load(path):
    try: return json.loads(path.read_text(encoding="utf-8"))
    except (OSError,json.JSONDecodeError) as exc: raise ValueError(f"Lecture JSON impossible ({path}): {exc}") from exc

def _witness_ids(record):
    ids=set()
    if not isinstance(record,dict) or not record: raise ValueError("Témoin r12 invalide ou vide")
    for origin,pair in record.items():
        if not isinstance(origin,str) or not origin: raise ValueError("Origine témoin vide")
        if not isinstance(pair,list) or len(pair)!=2: raise ValueError("Paire témoin invalide")
        evidence_id,path=pair
        if not isinstance(evidence_id,str) or not re.fullmatch(r"ev_[0-9a-f]{64}",evidence_id): raise ValueError("Identifiant témoin invalide")
        if not isinstance(path,str) or not path.strip(): raise ValueError("Chemin témoin vide")
        ids.add(evidence_id)
    return ids

def _validate_card(card,path,functions,witnesses):
    if not isinstance(card,dict) or set(card)!=FIELDS: raise ValueError(f"Schéma exact invalide : {path}")
    addr=card["address"]
    if not isinstance(addr,str) or not ADDR.fullmatch(addr): raise ValueError(f"Adresse invalide : {path}")
    if addr not in functions: raise ValueError(f"Adresse absente de l’inventaire : {addr}")
    if not isinstance(card["evidence_id"],str) or card["evidence_id"] not in _witness_ids(witnesses.get(addr,{})): raise ValueError(f"Preuve non témoin r12 pour {addr}")
    for key in TEXT_FIELDS:
        if not isinstance(card[key],str) or not card[key].strip(): raise ValueError(f"Champ vide/invalide {key} : {addr}")
    if not isinstance(card["unknowns"],list) or any(not isinstance(x,str) or not x.strip() for x in card["unknowns"]): raise ValueError(f"Inconnues invalides : {addr}")
    if card["status"] not in ("partial","understood"): raise ValueError(f"Statut invalide : {addr}")
    if card["review"] not in ("pending","Astra"): raise ValueError(f"Revue invalide : {addr}")
    if card["status"]=="understood" and (card["unknowns"] or card["review"]!="Astra"): raise ValueError(f"Compréhension exigeant aucune inconnue et revue Astra : {addr}")

def build_report(root):
    root=Path(root); inv=_load(root/"docs/decompile/progress-map-data.json"); r12=_load(root/"tools/rea/retained-dossiers-20261218-r12.json")
    ih=inv.get("binary",{}).get("sha256"); rh=r12.get("binary_sha256")
    if not isinstance(ih,str) or not re.fullmatch(r"[0-9a-f]{64}",ih) or ih!=rh or not isinstance(rh,str) or not re.fullmatch(r"[0-9a-f]{64}",rh): raise ValueError("SHA commun invalide ou incohérent entre inventaire et r12")
    funcs={}
    for item in inv.get("functions",[]):
        raw=item.get("address",""); addr=raw[2:] if isinstance(raw,str) and raw.startswith("0x") else raw
        if not isinstance(addr,str) or not ADDR.fullmatch(addr) or addr in funcs: raise ValueError(f"Adresse d’inventaire invalide ou dupliquée : {raw}")
        funcs[addr]=item
    witnesses=r12.get("witnesses",{})
    counts=r12.get("counts",{})
    if not isinstance(witnesses,dict) or not isinstance(counts,dict): raise ValueError("Témoins ou compteurs r12 invalides")
    if counts.get("denominator")!=len(funcs) or counts.get("retained")!=len(witnesses): raise ValueError("Compteurs r12 incohérents avec inventaire/témoins")
    for address,record in witnesses.items():
        if not isinstance(address,str) or not ADDR.fullmatch(address): raise ValueError(f"Adresse témoin invalide : {address}")
        _witness_ids(record)
    cards={}; carddir=root/"docs/function-cards"
    for path in sorted(carddir.glob("*.json")):
        card=_load(path); _validate_card(card,path,funcs,witnesses); addr=card["address"]
        if addr in cards: raise ValueError(f"Fiches en doublon : {addr}")
        cards[addr]=card
    symbols=_load(root/'docs/projects/native-symbols.json')
    if not isinstance(symbols,dict): raise ValueError('Registre de noms invalide')
    for addr,name in symbols.items():
        if addr not in cards: raise ValueError(f'Symbole sans fiche : {addr}')
        if not isinstance(name,str) or not re.fullmatch(r'[A-Za-z][A-Za-z0-9_]*',name) or cards[addr]['name']!=name:
            raise ValueError(f'Nom divergent ou invalide : {addr}')
    if len(set(symbols.values()))!=len(symbols): raise ValueError('Nom en doublon')
    dossiers=set(witnesses); without=dossiers-set(funcs)
    if without: raise ValueError("Adresses de dossiers absentes de l’inventaire : "+", ".join(sorted(without)[:5]))
    partial=sum(c["status"]=="partial" and c["review"]=="Astra" for c in cards.values())
    understood=sum(c["status"]=="understood" and c["review"]=="Astra" for c in cards.values())
    pending=sum(c["review"]=="pending" for c in cards.values())
    lines=["# Suivi de compréhension des fonctions","",f"- SHA-256 commun aux deux relevés : `{ih}`",f"- Total inventorié : {len(funcs)}",f"- Dossiers r12 : {len(dossiers)}",f"- Sans dossier : {len(funcs)-len(dossiers)}",f"- Sans fiche : {len(funcs)-len(cards)}",f"- En attente : {pending}",f"- Partiel revu : {partial}",f"- Compris revu : {understood}","- Émulation/C#/Godot : non mesurés","", "## Fiches évaluées",""]
    for addr,c in sorted(cards.items()):
        lines += [f"### {addr} — {c['name']}",f"- Rôle : {c['role']}",f"- Appelants : {c['callers']}",f"- Entrées : {c['inputs']}",f"- Sorties : {c['outputs']}",f"- Effets : {c['effects']}",f"- Inconnues : {' ; '.join(c['unknowns']) if c['unknowns'] else 'aucune'}",f"- État : {c['status']} ; revue : {c['review']}",f"- Preuve : `{c['evidence_id']}`",""]
    return "\n".join(lines)

def main():
    parser=argparse.ArgumentParser(description=__doc__); parser.add_argument("--root",type=Path,default=Path.cwd()); args=parser.parse_args()
    try: print(build_report(args.root))
    except ValueError as exc: parser.error(str(exc))

if __name__=="__main__": main()
