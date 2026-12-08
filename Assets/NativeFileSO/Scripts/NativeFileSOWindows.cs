// 	Copyright (c) 2019 Keiwan Donyagard
//
//  This Source Code Form is subject to the terms of the Mozilla Public
//  License, v. 2.0. If a copy of the MPL was not distributed with this
//  file, You can obtain one at http://mozilla.org/MPL/2.0/.

//#define UNITY_STANDALONE_WIN
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN

using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using UnityEngine;

namespace Keiwando.NFSO {

	// Windows dialogs now go through Win32FileDialog (comdlg32.dll via P/Invoke)
	// instead of the old managed dialog libraries, which IL2CPP cannot link.
	public class NativeFileSOWindows: INativeFileSODesktop {

		[DllImport("user32.dll")]
		private static extern IntPtr GetActiveWindow();

		public static NativeFileSOWindows shared = new NativeFileSOWindows();

		private static OpenedFile[] _noFiles = new OpenedFile[0];
		private static string[] _noPaths = new string[0];

		private bool isBusy = false;

		public void OpenFile(SupportedFileType[] fileTypes, Action<bool, OpenedFile> onCompletion) {

			var openedFiles = OpenFilesSync(fileTypes, false);

			if (onCompletion != null) {
				if (openedFiles.Length > 0) {
					onCompletion(true, openedFiles[0]);
				} else {
					onCompletion(false, null);
				}
			}
		}

		public void OpenFiles(SupportedFileType[] supportedTypes, Action<bool, OpenedFile[]> onCompletion) {
			OpenFiles(supportedTypes, true, "", "", onCompletion);
		}

		public void SaveFile(FileToSave file) {

			SaveFile(file, "", "");
		}

		// MARK: - INativeFileSODesktop

		public void OpenFiles(SupportedFileType[] fileTypes, bool canSelectMultiple,
					   		  string title, string directory,
					   		  Action<bool, OpenedFile[]> onCompletion) {

			var openedFiles = OpenFilesSync(fileTypes, canSelectMultiple, title, directory);
			isBusy = false;
			var filesWereOpened = openedFiles.Length != 0;
			if (onCompletion != null) {
				onCompletion(filesWereOpened, openedFiles);
			}
		}

		public OpenedFile[] OpenFilesSync(SupportedFileType[] fileTypes, bool canSelectMultiple = true,
								   		  string title = "", string directory = "") {

			var paths = SelectOpenPathsSync(fileTypes, canSelectMultiple, title, directory);
			var openedFiles = new List<OpenedFile>();

			foreach (var path in paths) {
				var file = NativeFileSOMacWin.FileFromPath(path);
				if (file != null) {
					openedFiles.Add(file);
				}
			}
			isBusy = false;

			return openedFiles.ToArray();
		}

		public void SelectOpenPaths(SupportedFileType[] fileTypes, bool canSelectMultiple,
							 		string title, string directory,
							 		Action<bool, string[]> onCompletion) {

			var paths = SelectOpenPathsSync(fileTypes, canSelectMultiple, title, directory);
			isBusy = false;
			if (onCompletion != null) {
				var pathsSelected = paths.Length != 0;
				onCompletion(pathsSelected, paths);
			}
		}

		public string[] SelectOpenPathsSync(SupportedFileType[] fileTypes, bool canSelectMultiple = true,
									 		string title = "", string directory = "") {

			if (isBusy) { return _noPaths; }
			isBusy = true;

			// Single selection only (canSelectMultiple is ignored); Tasker never opens multiple files.
			var filter = (fileTypes != null && fileTypes.Length > 0) ? EncodeFilters(fileTypes) : null;
			var path = Win32FileDialog.Open(GetActiveWindow(), filter, title,
			                                string.IsNullOrEmpty(directory) ? null : directory);
			isBusy = false;

			return path != null ? new[] { path } : _noPaths;
		}

		public void SaveFile(FileToSave file, string title, string directory) {

			if (isBusy) return;
			isBusy = true;

			var startName = string.IsNullOrEmpty(directory) ? file.Name : CreateFilenameForSaveDialog(directory, file.Name);
			var filter = file.FileType != null ? EncodeFilters(new[] { file.FileType }) : null;
			var path = Win32FileDialog.Save(GetActiveWindow(), filter, title, startName, file.Extension);
			isBusy = false;

			if (path != null) {
				NativeFileSOMacWin.SaveFileToPath(file, path);
			}
		}

		public void SelectSavePath(FileToSave file,
								   string title,
								   string directory,
								   Action<bool, string> onCompletion) {

			var path = SelectSavePathSync(file, title, directory);
			if (onCompletion != null) {
				onCompletion(path != null, path);
			}
		}

		public string SelectSavePathSync(FileToSave file,
								  		 string title,
										 string directory) {
				return SelectSavePathSync(new SupportedFileType[] { file.FileType }, file.Name, title, directory);
		}

		public void SelectSavePath(SupportedFileType[] fileTypes,
												string defaultFileName,
												string title,
												string directory,
												Action<bool, string> onCompletion) {

			var path = SelectSavePathSync(fileTypes, defaultFileName, title, directory);
			if (onCompletion != null) {
				onCompletion(path != null, path);
			}
		}

		public string SelectSavePathSync(SupportedFileType[] fileTypes,
															string defaultFileName,
															string title,
															string directory) {

			if (isBusy) { return null; }
			isBusy = true;

			var startName = string.IsNullOrEmpty(directory) ? defaultFileName : CreateFilenameForSaveDialog(directory, defaultFileName);
			string filter = null, ext = null;
			if (fileTypes.Length > 0) {
				filter = EncodeFilters(fileTypes);
				ext = fileTypes[0].Extension;
			}
			var path = Win32FileDialog.Save(GetActiveWindow(), filter, title, startName, ext);
			isBusy = false;

			return path;
		}

		// MARK: - Private Helpers

		private string CreateFilenameForSaveDialog(string directory, string name) {

			var sep = Path.DirectorySeparatorChar.ToString();
			if (!directory.EndsWith(sep)) {
				return string.Format("{0}{1}{2}", directory, sep, name);
			} else {
				return string.Format("{0}{1}", directory, name);
			}
		}

		private string EnsureStringEndsWith(string self, string end) {
			if(!self.EndsWith(end)) {
				return self + end;
			} else {
				return self;
			}
		}

		private string EncodeFilters(SupportedFileType[] types) {
			return string.Join("|", types.Select(delegate(SupportedFileType x){
				var ext = "*.*";
				if (!x.Extension.Equals(string.Empty)) {
					ext = string.Join(";", x.Extension.Split('|').Select(
						str => string.Format("*.{0}", str)
					).ToArray());
				}
				return string.Format("{0} ({1})|{1}", x.Name, ext);
			}).ToArray());

		}
	}
}

#endif
