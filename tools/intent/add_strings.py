#!/usr/bin/env python3
"""Adds (or refreshes) the strings and settings-catalog entries of the natural-language module (M4 INTENT).
Run from the repository root. Idempotent: existing keys are overwritten by key, new keys are appended."""
import collections, json

D = "src/Terra.Core/"
EN, FR = collections.OrderedDict(), collections.OrderedDict()

def put(k, en, fr):
    EN[k] = en
    FR[k] = fr

# ---------------------------------------------------------------- window and command
put("intent.ui.title", "Terrain Do: say what you want", "Terrain Do : dites ce que vous voulez")
put("intent.ui.intro", "Type what you want in plain words, in English or French. You will see a plan first: nothing changes until you press Apply, and one Undo takes the whole plan back.", "Tapez ce que vous voulez avec des mots simples, en français ou en anglais. Vous verrez d'abord un plan : rien ne change avant d'appuyer sur Appliquer, et un seul Annuler reprend tout le plan.")
put("intent.ui.placeholder", "For example: make the selected wall red brick", "Par exemple : mets le mur sélectionné en brique rouge")
put("intent.ui.understand", "Understand", "Comprendre")
put("intent.ui.example", "Example:", "Exemple :")
put("intent.ui.nextExample", "Another example", "Un autre exemple")
put("intent.ui.useExample", "Use this example", "Utiliser cet exemple")
put("intent.ui.select", "Select objects in the model...", "Sélectionner des objets du modèle...")
put("intent.ui.selection", "Selected: {0}", "Sélection : {0}")
put("intent.ui.selectionNone", "Nothing is selected.", "Rien n'est sélectionné.")
put("intent.ui.help", "What can I say?", "Que puis-je dire ?")
put("intent.ui.back", "Back", "Retour")
put("intent.ui.exit", "Exit", "Quitter")
put("intent.ui.apply", "Apply the plan", "Appliquer le plan")
put("intent.ui.undo", "Undo the last plan", "Annuler le dernier plan")
put("intent.ui.plan", "The plan", "Le plan")
put("intent.ui.question", "A question first", "D'abord une question")
put("intent.ui.answer", "Answer", "Répondre")
put("intent.ui.typeAnswer", "Or type the answer here", "Ou tapez la réponse ici")
put("intent.ui.result", "Result", "Résultat")
put("intent.ui.assumed", "Assumed:", "Hypothèse :")
put("intent.ui.check", "Check:", "À vérifier :")
put("intent.ui.nothingYet", "Nothing has changed yet.", "Rien n'a encore changé.")
put("intent.ui.confidence.high", "I am sure I understood.", "Je suis sûr d'avoir compris.")
put("intent.ui.confidence.medium", "I think I understood. Please check the plan.", "Je pense avoir compris. Vérifiez le plan.")
put("intent.ui.confidence.low", "I am not sure I understood.", "Je ne suis pas sûr d'avoir compris.")
put("intent.ui.llm.group", "Online language model (optional)", "Modèle de langage en ligne (facultatif)")
put("intent.ui.llm.tip", "Off by default. When on, and only if the built-in grammar does not understand, your sentence is sent to the service you name in the settings. No key is included: you use your own.", "Désactivé par défaut. Quand il est activé, et seulement si la grammaire intégrée ne comprend pas, votre phrase est envoyée au service indiqué dans les réglages. Aucune clé n'est fournie : vous utilisez la vôtre.")
put("intent.ui.llm.what", "Show exactly what would be sent", "Montrer exactement ce qui serait envoyé")
put("intent.ui.llm.consent", "I have read what is sent and I agree", "J'ai lu ce qui est envoyé et je suis d'accord")
put("intent.ui.llm.enable", "Use the online language model when the built-in grammar does not understand", "Utiliser le modèle de langage en ligne quand la grammaire intégrée ne comprend pas")
put("intent.ui.llm.body", "The exact text that would be sent (without your key):", "Le texte exact qui serait envoyé (sans votre clé) :")
put("intent.ui.llm.sent", "Requests sent so far: {0}", "Demandes envoyées jusqu'ici : {0}")
put("intent.ui.waiting", "Asking the online language model...", "Consultation du modèle de langage en ligne...")
put("intent.module.reportOpened", "The site report window was opened.", "La fenêtre du rapport de site a été ouverte.")
put("intent.module.reportFailed", "The site report could not be opened.", "Le rapport de site n'a pas pu être ouvert.")
put("intent.module.unknown", "This module has no command to run.", "Ce module n'a pas de commande à lancer.")
put("intent.module.opened", "The command was started.", "La commande a été lancée.")
put("intent.module.failed", "The command could not be started.", "La commande n'a pas pu être lancée.")
put("intent.cmd.prompt", "Type your request (Enter alone shows how)", "Tapez votre demande (Entrée seule montre comment)")
put("intent.cmd.confirm", "Apply the plan?", "Appliquer le plan ?")
put("intent.cmd.select", "Select the objects to work on, then press Enter", "Sélectionnez les objets sur lesquels travailler, puis appuyez sur Entrée")
put("intent.cmd.cancelled", "Cancelled; nothing was changed.", "Annulé ; rien n'a été modifié.")
put("intent.opt.apply", "Apply", "Appliquer")
put("intent.opt.cancel", "Cancel", "Annuler")
put("intent.undo.name", "Terrain Do", "Terrain Do")
put("intent.place.set", "Working place set to {0} ({1}). Use TerrainLocate to get data for it.", "Lieu de travail réglé sur {0} ({1}). Utilisez TerrainLocate pour obtenir des données.")

# ---------------------------------------------------------------- messages 1110 to 1119
MSG = [
    ("W1110", "The request was not understood well enough to act; nothing was changed.", "Say it in other words, or try one of the examples.",
     "La demande n'a pas été assez bien comprise pour agir ; rien n'a été modifié.", "Dites-le autrement, ou essayez l'un des exemples."),
    ("W1111", "The request says not to do something; nothing was changed.", "Say what you do want instead.",
     "La demande dit de ne pas faire quelque chose ; rien n'a été modifié.", "Dites plutôt ce que vous voulez."),
    ("E1112", "{0} is not available yet: the {1} module is still being built.", "Nothing was done; the other parts of the request are not affected.",
     "{0} n'est pas encore disponible : le module {1} est en cours de construction.", "Rien n'a été fait ; les autres parties de la demande ne sont pas touchées."),
    ("W1113", "The number {0} can be read two ways.", "Choose one, or write the number without separators.",
     "Le nombre {0} peut se lire de deux façons.", "Choisissez-en une, ou écrivez le nombre sans séparateur."),
    ("E1114", "Nothing suitable is selected: {0}.", "Select it in the viewport, then ask again.",
     "Rien de convenable n'est sélectionné : {0}.", "Sélectionnez-le dans la vue, puis redemandez."),
    ("I1115", "A plan of {0} step(s) is ready; nothing changes until you confirm.", "",
     "Un plan de {0} étape(s) est prêt ; rien ne change avant votre confirmation.", ""),
    ("I1116", "The plan was applied ({0} step(s)); Undo takes it back.", "",
     "Le plan a été appliqué ({0} étape(s)) ; Annuler le reprend.", ""),
    ("E1117", "The online language model cannot be used: {0}.", "It is optional; the built-in grammar works without it.",
     "Le modèle de langage en ligne ne peut pas être utilisé : {0}.", "Il est facultatif ; la grammaire intégrée fonctionne sans lui."),
    ("W1118", "The language model's answer was not usable and was ignored.", "Say the request in other words.",
     "La réponse du modèle de langage était inutilisable et a été ignorée.", "Dites la demande autrement."),
    ("E1119", "The plan could not be carried out: {0}.", "Nothing was changed.",
     "Le plan n'a pas pu être exécuté : {0}.", "Rien n'a été modifié."),
]
for code, t, f, tf, ff in MSG:
    EN["msg.%s.en" % code] = t
    EN["msg.%s.fixen" % code] = f
    EN["msg.%s.text" % code] = t
    EN["msg.%s.fix" % code] = f
    FR["msg.%s.en" % code] = t
    FR["msg.%s.fixen" % code] = f
    FR["msg.%s.text" % code] = tf
    FR["msg.%s.fix" % code] = ff

def patch(name, new):
    path = D + name
    raw = open(path, encoding="utf-8").read()
    doc = json.loads(raw, object_pairs_hook=collections.OrderedDict)
    for k, v in new.items():
        doc[k] = v
    text = json.dumps(doc, indent=1, ensure_ascii=False)
    open(path, "w", encoding="utf-8").write(text + ("\n" if raw.endswith("\n") else ""))

patch("Terra.Strings.Strings.en.json", EN)
patch("Terra.Strings.Strings.fr.json", FR)

# ---------------------------------------------------------------- settings catalog
CAT = [
    ("Intent.LlmEnabled", "more", "Use the online language model", "Off by default. When on, and only when the built-in grammar does not understand a request, the sentence can be sent to the service named in Intent.LlmEndpoint. It also needs your consent in the TerrainDo window and your own key.", ["language model", "llm", "online", "ai", "privacy"],
     "Utiliser le modèle de langage en ligne", "Désactivé par défaut. Quand il est activé, et seulement si la grammaire intégrée ne comprend pas une demande, la phrase peut être envoyée au service indiqué dans Intent.LlmEndpoint. Il faut aussi votre consentement dans la fenêtre TerrainDo et votre propre clé.", ["modèle de langage", "llm", "en ligne", "ia", "confidentialité"]),
    ("Intent.LlmConsentVersion", "more", "Agreed version of the \"what is sent\" text", "0 means you have not agreed. The TerrainDo window sets it when you tick \"I have read what is sent and I agree\"; a new version of the text asks again.", ["consent", "agree", "privacy"],
     "Version acceptée du texte « ce qui est envoyé »", "0 signifie que vous n'avez pas accepté. La fenêtre TerrainDo le règle quand vous cochez « J'ai lu ce qui est envoyé et je suis d'accord » ; une nouvelle version du texte redemande.", ["consentement", "accord", "confidentialité"]),
    ("Intent.LlmEndpoint", "more", "Language model address", "The https address of the language model service. Only https is accepted.", ["language model", "address", "url", "endpoint"],
     "Adresse du modèle de langage", "L'adresse https du service de modèle de langage. Seul https est accepté.", ["modèle de langage", "adresse", "url"]),
    ("Intent.LlmModel", "more", "Language model name", "The model that is asked, as the service names it.", ["language model", "model name"],
     "Nom du modèle de langage", "Le modèle interrogé, tel que le service le nomme.", ["modèle de langage", "nom du modèle"]),
    ("Intent.LlmKeyVariable", "more", "Environment variable that holds your key", "The name of the environment variable on this computer that holds your own key. The key itself is never stored in the settings and no key is included with Terrain Builder.", ["key", "api key", "secret", "environment"],
     "Variable d'environnement qui contient votre clé", "Le nom de la variable d'environnement de cet ordinateur qui contient votre propre clé. La clé elle-même n'est jamais enregistrée dans les réglages et aucune clé n'est fournie avec Terrain Builder.", ["clé", "clé api", "secret", "environnement"]),
    ("Intent.LlmTimeoutSeconds", "more", "Seconds to wait for the language model", "After this many seconds the request is dropped and the built-in answer is kept.", ["language model", "timeout", "wait"],
     "Secondes d'attente du modèle de langage", "Passé ce délai, la demande est abandonnée et la réponse intégrée est conservée.", ["modèle de langage", "délai", "attente"]),
    ("Intent.ShowUnderstanding", "common", "Show how a request was understood", "Shows, above the plan, how sure the natural-language commands are of what they understood.", ["natural language", "confidence", "understanding"],
     "Montrer comment la demande a été comprise", "Montre, au-dessus du plan, à quel point les commandes en langage naturel sont sûres d'avoir compris.", ["langage naturel", "confiance", "compréhension"]),
    ("Intent.ExampleLanguage", "more", "Language of the examples", "auto follows Rhino's language; en or fr forces one.", ["examples", "language"],
     "Langue des exemples", "auto suit la langue de Rhino ; en ou fr impose l'une des deux.", ["exemples", "langue"]),
]
cpath = D + "Terra.SettingsCatalog.json"
raw = open(cpath, encoding="utf-8").read()
cat = json.loads(raw, object_pairs_hook=collections.OrderedDict)
have = {s["path"]: i for i, s in enumerate(cat["settings"])}
for path, tier, le, te, ke, lf, tf, kf in CAT:
    entry = collections.OrderedDict([
        ("path", path), ("step", "Model.Style"), ("tier", tier),
        ("en", collections.OrderedDict([("label", le), ("tip", te), ("keywords", ke)])),
        ("fr", collections.OrderedDict([("label", lf), ("tip", tf), ("keywords", kf)])),
    ])
    if path in have:
        cat["settings"][have[path]] = entry
    else:
        cat["settings"].append(entry)
open(cpath, "w", encoding="utf-8").write(json.dumps(cat, indent=1, ensure_ascii=False) + ("\n" if raw.endswith("\n") else ""))
print(len(EN), len(FR), len(CAT))
