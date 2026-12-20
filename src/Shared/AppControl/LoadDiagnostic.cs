using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace Terra.AppControl
{
	/// <summary>Why a part of Terrain Builder could not be loaded, as far as the exception tells.</summary>
	internal enum LoadCause
	{
		/// <summary>Not a load problem the diagnostic can say anything about.</summary>
		Unknown,

		/// <summary>The message or the error code says that a policy (App Control for Business, Windows Defender Application Control, AppLocker, Smart App Control, software restriction) refused the file. It is the likely cause, not a certainty.</summary>
		PolicyLikely,

		/// <summary>The file is missing or not where the plug-in expects it.</summary>
		FileMissing,

		/// <summary>The file is not a usable assembly for this runtime (wrong runtime, damaged, or the download was cut short).</summary>
		BadImage,

		/// <summary>Windows refused access (the file is locked, or marked as downloaded from the internet and blocked, or the folder is protected).</summary>
		AccessDenied
	}

	/// <summary>
	/// The startup diagnostic: what to tell the person, and a short text report, when Terrain Builder (or one of its libraries) cannot be loaded, or when its files carry no signature.
	/// It uses the base class library only, so it works when the other Terra assemblies are the ones that failed. The texts are in English and French here (and not in the string catalog)
	/// for the same reason: the catalog lives in an assembly that may be the blocked one. Everything it says about Windows policy is a pointer to check, never a fact it has verified.
	/// </summary>
	internal static class LoadDiagnostic
	{
		/// <summary>HRESULT 0x800711C7 = HRESULT_FROM_WIN32(4551, ERROR_APPCONTROL_BLOCK), 0x800704EC = HRESULT_FROM_WIN32(1260, ERROR_ACCESS_DISABLED_BY_POLICY).</summary>
		public static readonly int[] PolicyHResults = { unchecked((int)0x800711C7), unchecked((int)0x800704EC) };

		private static readonly string[] PolicyWords =
		{
			"application control", "app control", "blocked by", "has blocked", "group policy", "device guard", "code integrity", "applocker", "smart app control", "software restriction", "windows defender application control", "wdac", "this program is blocked",
			"contrôle d'application", "contrôle de l'application", "bloqué", "stratégie de groupe",
		};

		/// <summary>Reads the exception and the exceptions inside it.</summary>
		public static LoadCause Classify(Exception ex)
		{
			LoadCause best = LoadCause.Unknown;
			int guard = 0;
			for (Exception e = ex; e != null && guard < 8; e = e.InnerException, guard++)
			{
				int h = e.HResult;
				string text = (e.Message ?? "").ToLowerInvariant();
				if (Array.IndexOf(PolicyHResults, h) >= 0)
				{
					return LoadCause.PolicyLikely;
				}
				foreach (string w in PolicyWords)
				{
					if (text.IndexOf(w, StringComparison.Ordinal) >= 0 && (e is FileLoadException || e is BadImageFormatException || e is TypeInitializationException || e is TypeLoadException || e is FileNotFoundException || e is UnauthorizedAccessException || e is System.Reflection.ReflectionTypeLoadException || e is System.Reflection.TargetInvocationException))
					{
						return LoadCause.PolicyLikely;
					}
				}
				if (e is BadImageFormatException && best == LoadCause.Unknown)
				{
					best = LoadCause.BadImage;
				}
				else if (e is FileNotFoundException && best == LoadCause.Unknown)
				{
					best = LoadCause.FileMissing;
				}
				else if (e is UnauthorizedAccessException && best == LoadCause.Unknown)
				{
					best = LoadCause.AccessDenied;
				}
				else if (e is FileLoadException && best == LoadCause.Unknown)
				{
					// a load failure with no policy wording: the commonest other reasons are a blocked download and a locked file
					best = h == unchecked((int)0x80070005) ? LoadCause.AccessDenied : LoadCause.Unknown;
				}
			}
			return best;
		}

		/// <summary>
		/// True for exceptions that mean "an assembly could not be loaded" (the diagnostic is meant for these). A FileNotFoundException or BadImageFormatException about a data file
		/// of the user (a tile, a photo) is not one: only those that name an assembly (a name with ", Version=" or a program file extension) count.
		/// </summary>
		public static bool IsLoadFailure(Exception ex)
		{
			int guard = 0;
			for (Exception e = ex; e != null && guard < 8; e = e.InnerException, guard++)
			{
				if (e is FileLoadException || e is TypeLoadException || e is System.Reflection.ReflectionTypeLoadException)
				{
					return true;
				}
				if ((e is FileNotFoundException || e is BadImageFormatException) && NamesAnAssembly(e))
				{
					return true;
				}
			}
			return false;
		}

		private static bool NamesAnAssembly(Exception e)
		{
			string name = null;
			FileNotFoundException fn = e as FileNotFoundException;
			BadImageFormatException bi = e as BadImageFormatException;
			if (fn != null)
			{
				name = fn.FileName;
			}
			else if (bi != null)
			{
				name = bi.FileName;
			}
			string text = ((name ?? "") + " " + (e.Message ?? "")).ToLowerInvariant();
			if (text.IndexOf(", version=", StringComparison.Ordinal) >= 0 || text.IndexOf("could not load file or assembly", StringComparison.Ordinal) >= 0 || text.IndexOf("impossible de charger le fichier ou l'assembly", StringComparison.Ordinal) >= 0)
			{
				return true;
			}
			string ext = string.IsNullOrEmpty(name) ? "" : Path.GetExtension(name).ToLowerInvariant();
			return ext == ".dll" || ext == ".rhp" || ext == ".gha" || ext == ".exe";
		}

		/// <summary>The name of the file the exception is about, when it says (FileLoadException, FileNotFoundException and BadImageFormatException carry it).</summary>
		public static string FileOf(Exception ex)
		{
			int guard = 0;
			for (Exception e = ex; e != null && guard < 8; e = e.InnerException, guard++)
			{
				string name = null;
				FileLoadException fl = e as FileLoadException;
				FileNotFoundException fn = e as FileNotFoundException;
				BadImageFormatException bi = e as BadImageFormatException;
				if (fl != null)
				{
					name = fl.FileName;
				}
				else if (fn != null)
				{
					name = fn.FileName;
				}
				else if (bi != null)
				{
					name = bi.FileName;
				}
				if (!string.IsNullOrEmpty(name))
				{
					return name;
				}
			}
			return "";
		}

		/// <summary>One file of the plug-in folder and what its header says.</summary>
		internal sealed class FileState
		{
			public string Name;

			public SignatureState Signature;

			public bool IsOurs;
		}

		/// <summary>The signature state of every program file of the folder (the Terra ones, and the third-party ones for the count).</summary>
		public static List<FileState> Inspect(string folder)
		{
			List<FileState> list = new List<FileState>();
			if (string.IsNullOrEmpty(folder) || !Directory.Exists(folder))
			{
				return list;
			}
			List<string> files = new List<string>();
			foreach (string pattern in new[] { "*.dll", "*.rhp", "*.gha", "*.exe" })
			{
				files.AddRange(Directory.GetFiles(folder, pattern, SearchOption.TopDirectoryOnly));
			}
			files.Sort(StringComparer.OrdinalIgnoreCase);
			foreach (string f in files)
			{
				list.Add(new FileState { Name = Path.GetFileName(f), Signature = PeSignature.InspectFile(f), IsOurs = PeSignature.IsTerraBinary(f) });
			}
			return list;
		}

		/// <summary>Counts for the report: Terra files, signed among them, not a readable PE.</summary>
		public static void Count(IList<FileState> files, out int ours, out int signed, out int unreadable)
		{
			ours = 0;
			signed = 0;
			unreadable = 0;
			foreach (FileState s in files)
			{
				if (!s.IsOurs)
				{
					continue;
				}
				ours++;
				if (s.Signature == SignatureState.Signed)
				{
					signed++;
				}
				else if (s.Signature == SignatureState.NotPe)
				{
					unreadable++;
				}
			}
		}

		private static string L(bool fr, string en, string frText)
		{
			return fr ? frText : en;
		}

		/// <summary>One or two lines for the person: what happened and what to do next. This is the text of the load-failure dialog and of the command line.</summary>
		public static string Message(LoadCause cause, string file, string reportPath, bool french)
		{
			string name = string.IsNullOrEmpty(file) ? L(french, "a Terrain Builder file", "un fichier de Terrain Builder") : file;
			string tail = string.IsNullOrEmpty(reportPath) ? "" : L(french, " A short report was written to: ", " Un court rapport a été écrit dans : ") + reportPath;
			switch (cause)
			{
			case LoadCause.PolicyLikely:
				return L(french,
					"Windows probably refused to load " + name + ": a security policy (App Control for Business, AppLocker or a similar rule) seems to allow only signed or approved programs, and Terrain Builder's files are not signed with a certificate that policy trusts. Ask your IT administrator to allow Terrain Builder (see the report for what to ask for)." + tail,
					"Windows a probablement refusé de charger " + name + " : une stratégie de sécurité (App Control for Business, AppLocker ou une règle semblable) semble n'autoriser que des programmes signés ou approuvés, et les fichiers de Terrain Builder ne sont pas signés avec un certificat que cette stratégie approuve. Demandez à votre administrateur informatique d'autoriser Terrain Builder (le rapport dit quoi demander)." + tail);
			case LoadCause.FileMissing:
				return L(french,
					name + " is missing from the Terrain Builder folder. Reinstall the package (or restore the file) and restart Rhino." + tail,
					name + " manque dans le dossier de Terrain Builder. Réinstallez le paquet (ou restaurez le fichier) puis redémarrez Rhino." + tail);
			case LoadCause.BadImage:
				return L(french,
					name + " could not be read as a program for this version of Rhino (damaged file, an incomplete download, or a folder built for the other .NET runtime). Reinstall the package and restart Rhino." + tail,
					name + " n'a pas pu être lu comme un programme pour cette version de Rhino (fichier abîmé, téléchargement incomplet ou dossier prévu pour l'autre environnement .NET). Réinstallez le paquet puis redémarrez Rhino." + tail);
			case LoadCause.AccessDenied:
				return L(french,
					"Windows refused access to " + name + ". If the package came from the internet, right-click the .yak/.rhi or the zip, open Properties and tick Unblock, then install again. A folder protected by another program can cause the same message." + tail,
					"Windows a refusé l'accès à " + name + ". Si le paquet vient d'internet, faites un clic droit sur le .yak/.rhi ou le zip, ouvrez Propriétés et cochez Débloquer, puis réinstallez. Un dossier protégé par un autre programme peut donner le même message." + tail);
			default:
				return L(french,
					name + " could not be loaded. The details are in the report and in the Terrain Builder log." + tail,
					name + " n'a pas pu être chargé. Les détails sont dans le rapport et dans le journal de Terrain Builder." + tail);
			}
		}

		/// <summary>The short text report (plain text, about 40 lines). <paramref name="failure"/> may be null for a report on a plug-in that did load.</summary>
		public static string Report(string folder, Exception failure, IList<FileState> files, bool french, DateTime utcNow, string version)
		{
			LoadCause cause = failure == null ? LoadCause.Unknown : Classify(failure);
			string file = failure == null ? "" : FileOf(failure);
			int ours, signed, unreadable;
			Count(files, out ours, out signed, out unreadable);
			StringBuilder sb = new StringBuilder();
			sb.Append(L(french, "Terrain Builder - start-up report", "Terrain Builder - rapport de démarrage")).Append(" (").Append(version ?? "").Append(", ").Append(utcNow.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture)).Append(" UTC)\n\n");
			sb.Append(L(french, "What happened: ", "Ce qui s'est passé : "));
			if (failure == null)
			{
				sb.Append(L(french, "Terrain Builder loaded. This report only lists whether its files carry a signature.", "Terrain Builder s'est chargé. Ce rapport indique seulement si ses fichiers portent une signature.")).Append('\n');
			}
			else
			{
				sb.Append(failure.GetType().Name).Append(": ").Append(Flat(failure.Message)).Append('\n');
				sb.Append(L(french, "Probable cause: ", "Cause probable : ")).Append(CauseText(cause, french)).Append('\n');
			}
			sb.Append(L(french, "File named by the error: ", "Fichier nommé par l'erreur : ")).Append(string.IsNullOrEmpty(file) ? L(french, "(none)", "(aucun)") : file).Append('\n');
			sb.Append(L(french, "Plug-in folder: ", "Dossier du plug-in : ")).Append(folder ?? "").Append('\n');
			sb.Append(L(french, "Terrain Builder files: ", "Fichiers de Terrain Builder : ")).Append(ours.ToString(CultureInfo.InvariantCulture)).Append(L(french, ", with an Authenticode signature attached: ", ", avec une signature Authenticode attachée : ")).Append(signed.ToString(CultureInfo.InvariantCulture));
			if (unreadable > 0)
			{
				sb.Append(L(french, ", not readable as program files: ", ", illisibles comme fichiers programme : ")).Append(unreadable.ToString(CultureInfo.InvariantCulture));
			}
			sb.Append('\n');
			sb.Append(L(french,
				"(\"Attached\" only says that a signature block is present. Whether it is valid and trusted by your policy is not checked here.)\n",
				"(\"Attachée\" dit seulement qu'un bloc de signature est présent. Sa validité et la confiance que votre stratégie lui accorde ne sont pas vérifiées ici.)\n"));
			int shown = 0;
			foreach (FileState s in files)
			{
				if (s.IsOurs && s.Signature != SignatureState.Signed && shown < 12)
				{
					sb.Append("  - ").Append(s.Name).Append(": ").Append(s.Signature == SignatureState.NotPe ? L(french, "not readable", "illisible") : L(french, "unsigned", "non signé")).Append('\n');
					shown++;
				}
			}
			sb.Append('\n').Append(L(french, "Where Windows may have written the reason (pointers to check, not a promise that anything is there):", "Où Windows a pu écrire la raison (pistes à vérifier, rien ne garantit qu'il y ait une trace) :")).Append('\n');
			sb.Append(L(french,
				"  Event Viewer > Applications and Services Logs > Microsoft > Windows > CodeIntegrity > Operational.\n  Look for events 3076 and 3077 (a file did not meet the policy: allowed in audit mode / blocked) and 3033 and 3034 (the signing-level requirements). The event names the file and the policy.\n  AppLocker: Microsoft > Windows > AppLocker (MSI and DLL / EXE and DLL).\n",
				"  Observateur d'événements > Journaux des applications et des services > Microsoft > Windows > CodeIntegrity > Operational.\n  Cherchez les événements 3076 et 3077 (un fichier ne respecte pas la stratégie : autorisé en mode audit / bloqué) et 3033 et 3034 (niveaux de signature exigés). L'événement nomme le fichier et la stratégie.\n  AppLocker : Microsoft > Windows > AppLocker (MSI and DLL / EXE and DLL).\n"));
			sb.Append('\n').Append(L(french, "What you can do:", "Ce que vous pouvez faire :")).Append('\n');
			sb.Append(L(french,
				"  1. Send this report to your IT administrator and ask for a supplemental App Control policy (or a signer rule) that allows Terrain Builder's files.\n  2. Or sign the files with a code-signing certificate of your organisation (the package script supports this: see docs/APP_CONTROL.md) and ask the administrator to trust that signer.\n  3. Do not turn the policy off yourself: it is there for a reason, and Terrain Builder cannot and does not try to get around it.\n",
				"  1. Envoyez ce rapport à votre administrateur informatique et demandez une stratégie App Control supplémentaire (ou une règle de signataire) qui autorise les fichiers de Terrain Builder.\n  2. Ou signez les fichiers avec un certificat de signature de code de votre organisation (le script de paquet le permet : voir docs/APP_CONTROL.md) et demandez à l'administrateur d'approuver ce signataire.\n  3. Ne désactivez pas la stratégie vous-même : elle existe pour une raison, et Terrain Builder ne cherche pas à la contourner.\n"));
			return sb.ToString();
		}

		private static string CauseText(LoadCause cause, bool fr)
		{
			switch (cause)
			{
			case LoadCause.PolicyLikely:
				return L(fr, "a security policy refused the file (App Control for Business, AppLocker or similar)", "une stratégie de sécurité a refusé le fichier (App Control for Business, AppLocker ou semblable)");
			case LoadCause.FileMissing:
				return L(fr, "a file is missing", "un fichier manque");
			case LoadCause.BadImage:
				return L(fr, "a file is damaged or built for another runtime", "un fichier est abîmé ou prévu pour un autre environnement d'exécution");
			case LoadCause.AccessDenied:
				return L(fr, "Windows refused access (blocked download or locked file)", "Windows a refusé l'accès (téléchargement bloqué ou fichier verrouillé)");
			default:
				return L(fr, "unknown", "inconnue");
			}
		}

		private static string Flat(string s)
		{
			return (s ?? "").Replace("\r", " ").Replace("\n", " ").Trim();
		}

		/// <summary>The folder an assembly was loaded from, or "".</summary>
		public static string FolderOf(System.Reflection.Assembly assembly)
		{
			try
			{
				return Path.GetDirectoryName(assembly.Location) ?? "";
			}
			catch (NotSupportedException)
			{
				return "";
			}
			catch (ArgumentException)
			{
				return "";
			}
		}

		/// <summary>The informational version of an assembly (for example "1.0.1-recovered"), or "".</summary>
		public static string VersionOf(System.Reflection.Assembly assembly)
		{
			object[] a = assembly.GetCustomAttributes(typeof(System.Reflection.AssemblyInformationalVersionAttribute), false);
			return a.Length > 0 ? ((System.Reflection.AssemblyInformationalVersionAttribute)a[0]).InformationalVersion : "";
		}

		/// <summary>Where the report is written: a folder of the user's local application data. Returns "" when no such folder exists.</summary>
		public static string ReportPath()
		{
			string baseDir = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
			if (string.IsNullOrEmpty(baseDir))
			{
				return "";
			}
			return Path.Combine(Path.Combine(baseDir, "TerrainBuilder"), "startup-report.txt");
		}

		/// <summary>Writes the report. Returns the path, or "" when it could not be written (never throws).</summary>
		public static string Write(string text)
		{
			try
			{
				string path = ReportPath();
				if (path.Length == 0)
				{
					return "";
				}
				Directory.CreateDirectory(Path.GetDirectoryName(path));
				File.WriteAllText(path, text, new UTF8Encoding(false));
				return path;
			}
			catch (IOException)
			{
				return "";
			}
			catch (UnauthorizedAccessException)
			{
				return "";
			}
		}

		/// <summary>Does everything for a failure in one call: inspects the folder, writes the report, returns the message for the person.</summary>
		public static string Handle(string folder, Exception failure, bool french, string version)
		{
			List<FileState> files;
			try
			{
				files = Inspect(folder);
			}
			catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
			{
				files = new List<FileState>();
			}
			string path = Write(Report(folder, failure, files, french, DateTime.UtcNow, version));
			return Message(Classify(failure), FileOf(failure), path, french);
		}
	}
}
