#!/usr/bin/env python3
"""Merges the strings of the site data module (M3 Env) into the two string resources of Terra.Core.

Run from the repository root:  python3 scripts/gen_env_strings.py
Idempotent: existing keys with the same names are replaced, nothing else is touched.  A test checks that every key used in the
code exists in both languages and that messages have the same placeholders.
"""
import json, os, sys
root = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from env_strings_report import R
from env_strings_ui import U
EN = os.path.join(root, 'src', 'Terra.Core', 'Terra.Strings.Strings.en.json')
FR = os.path.join(root, 'src', 'Terra.Core', 'Terra.Strings.Strings.fr.json')

# code -> (en text, en fix, fr text, fr fix)
MESSAGES = {
 'E1050': ("{0} is an online service ({1}) and online use is not allowed.", "Tick \"Allow Terrain Builder to use the internet for site data\" in the site report window (or set Env.OnlineConsent), or work from saved copies.",
           "{0} est un service en ligne ({1}) et l'usage en ligne n'est pas autorisé.", "Cochez « Autoriser Terrain Builder à utiliser Internet pour les données du site » dans la fenêtre du rapport de site (ou réglez Env.OnlineConsent), ou travaillez à partir des copies enregistrées."),
 'E1051': ("Offline mode is on and no saved copy exists for this place (topic: {0}).", "Switch offline mode off and allow online use once to load it; it is then saved on this computer.",
           "Le mode hors ligne est actif et aucune copie enregistrée n'existe pour ce lieu (thème : {0}).", "Désactivez le mode hors ligne et autorisez une fois l'usage en ligne pour les charger ; elles sont ensuite enregistrées sur cet ordinateur."),
 'E1052': ("The answer of {0} could not be understood: {1}.", "Try again later. If it keeps failing, report it with the network section of the report.",
           "La réponse de {0} n'a pas pu être comprise : {1}.", "Réessayez plus tard. Si cela continue, signalez-le avec la section réseau du rapport."),
 'E1053': ("The place cannot be used: {0}.", "Give a latitude between -90 and 90 and a longitude between -180 and 180, a known place name, or set the Earth anchor point of the Rhino file.",
           "Le lieu est inutilisable : {0}.", "Donnez une latitude entre -90 et 90 et une longitude entre -180 et 180, un nom de lieu connu, ou réglez le point d'ancrage terrestre du fichier Rhino."),
 'E1054': ("{0} did not answer: {1}.", "Check the internet connection, try again later, or work offline from saved copies.",
           "{0} n'a pas répondu : {1}.", "Vérifiez la connexion Internet, réessayez plus tard, ou travaillez hors ligne avec les copies enregistrées."),
 'E1055': ("A request was refused before it was sent: {0}.", "Only https requests to the services named in the consent text are allowed. Report this if you did not expect it.",
           "Une requête a été refusée avant l'envoi : {0}.", "Seules les requêtes https vers les services nommés dans le texte de consentement sont autorisées. Signalez-le si vous ne vous y attendiez pas."),
 'W1056': ("The data of the topic {0} is a saved copy from {1} ({2}).", "Allow online use and refresh (Env.RefreshData) to update it.",
           "Les données du thème {0} sont une copie enregistrée du {1} ({2}).", "Autorisez l'usage en ligne et actualisez (Env.RefreshData) pour la mettre à jour."),
 'W1057': ("The time zone was taken as {0} from the nearest known place ({1} km away) and may be wrong near a zone border.", "Set Env.TimeZone to your zone, for example Africa/Nairobi, or go online so that the weather service names it.",
           "Le fuseau horaire a été pris comme {0} d'après le lieu connu le plus proche ({1} km) et peut être faux près d'une limite de fuseau.", "Réglez Env.TimeZone sur votre fuseau, par exemple Africa/Nairobi, ou passez en ligne pour que le service météo le nomme."),
 'W1058': ("Part of the site data is missing: {0}.", "The report says what is missing and why; the other parts are complete.",
           "Une partie des données du site manque : {0}.", "Le rapport dit ce qui manque et pourquoi ; les autres parties sont complètes."),
 'I1059': ("Site data: {0} from the internet, {1} from saved copies, {2} not available.", "",
           "Données du site : {0} depuis Internet, {1} depuis des copies enregistrées, {2} non disponibles.", ""),
}

def main():
    en = json.load(open(EN, encoding='utf-8'))
    fr = json.load(open(FR, encoding='utf-8'))
    for code, (te, fe, tf, ff) in MESSAGES.items():
        for d in (en, fr):
            d['msg.%s.en' % code] = te
            d['msg.%s.fixen' % code] = fe
        en['msg.%s.text' % code] = te
        en['msg.%s.fix' % code] = fe
        fr['msg.%s.text' % code] = tf
        fr['msg.%s.fix' % code] = ff
    for table in (R, U):
        for key, (e, f) in table.items():
            en[key] = e
            fr[key] = f
    json.dump(en, open(EN, 'w', encoding='utf-8'), ensure_ascii=False, indent=1)
    json.dump(fr, open(FR, 'w', encoding='utf-8'), ensure_ascii=False, indent=1)
    open(EN, 'a').write('\n'); open(FR, 'a').write('\n')
    print('env strings merged:', len(MESSAGES), 'messages,', len(R) + len(U), 'keys')

main()
