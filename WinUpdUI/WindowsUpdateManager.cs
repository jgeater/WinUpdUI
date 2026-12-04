using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Microsoft.Win32;
using WUApiLib;

namespace WinUpdUI
{
    public class WindowsUpdateManager : IDisposable
    {
        /// <summary>
        /// Categorizes installed updates by type
        /// </summary>
        public enum UpdateCategory
        {
            FeatureUpdate,
            QualityUpdate,
            DriverUpdate,
            DefinitionUpdate,
            Other
        }

        private readonly UpdateSession _updateSession;
        private readonly IUpdateSearcher _updateSearcher;
        private bool _disposed;

        public WindowsUpdateManager()
        {
            _updateSession = new UpdateSession();
            _updateSearcher = _updateSession.CreateUpdateSearcher();
        }

        /// <summary>
        /// Gets available updates from Windows Update
        /// </summary>
        public List<UpdateInfo> GetAvailableUpdates(bool includeOptional = false)
        {
            var updates = new List<UpdateInfo>();
            ISearchResult searchResult = null;
            IUpdateCollection updateCollection = null;

            try
            {
                Console.WriteLine("Searching for updates...");

                // Check if drivers are excluded by MDM policy
                bool driversExcluded = CheckIfDriversExcludedByMDM();
                if (driversExcluded)
                {
                    Console.ForegroundColor = ConsoleColor.Yellow;
                    Console.WriteLine("⚠ Note: Driver updates are excluded by MDM policy (ExcludeWUDriversInQualityUpdate)");
                    Console.WriteLine("  Drivers will not appear in search results. Use --drivers to see blocked drivers.");
                    Console.ResetColor();
                }

                // Simplified search criteria - more compatible across systems
                string searchCriteria = includeOptional 
                    ? "IsInstalled=0" 
                    : "IsInstalled=0 and Type='Software'";

                searchResult = _updateSearcher.Search(searchCriteria);
                updateCollection = searchResult.Updates;

                Console.WriteLine($"Found {updateCollection.Count} update(s)");

                foreach (IUpdate update in updateCollection)
                {
                    try
                    {
                        updates.Add(new UpdateInfo
                        {
                            Title = update.Title,
                            Description = update.Description,
                            IsDownloaded = update.IsDownloaded,
                            IsMandatory = update.IsMandatory,
                            KBArticleIDs = GetKBArticles(update.KBArticleIDs),
                            MaxDownloadSize = update.MaxDownloadSize,
                            MinDownloadSize = update.MinDownloadSize,
                            RebootRequired = RequiresReboot(update),
                            SeverityLevel = update.MsrcSeverity,
                            UpdateID = GetUpdateId(update),
                            SupportUrl = update.SupportUrl,
                            Categories = GetCategories(update.Categories)
                        });
                    }
                    finally
                    {
                        ReleaseComObject(update);
                    }
                }
            }
            catch (COMException ex)
            {
                HandleSearchError(ex, "available updates");
            }
            finally
            {
                ReleaseComObject(updateCollection);
                ReleaseComObject(searchResult);
            }

            return updates;
        }

        /// <summary>
        /// Gets pending updates that are downloaded but not installed
        /// </summary>
        public List<UpdateInfo> GetPendingUpdates()
        {
            var updates = new List<UpdateInfo>();
            ISearchResult searchResult = null;
            IUpdateCollection updateCollection = null;

            try
            {
                Console.WriteLine("Searching for pending updates...");

                // Try simple search first
                try
                {
                    searchResult = _updateSearcher.Search("IsInstalled=0 and IsPresent=1");
                }
                catch (COMException)
                {
                    // Fallback to simpler criteria if IsPresent causes issues
                    searchResult = _updateSearcher.Search("IsInstalled=0");
                }

                updateCollection = searchResult.Updates;
                int pendingCount = 0;
                foreach (IUpdate update in updateCollection)
                {
                    try
                    {
                        // Filter for downloaded updates
                        if (update.IsDownloaded)
                        {
                            pendingCount++;
                            updates.Add(new UpdateInfo
                            {
                                Title = update.Title,
                                Description = update.Description,
                                IsDownloaded = update.IsDownloaded,
                                IsMandatory = update.IsMandatory,
                                KBArticleIDs = GetKBArticles(update.KBArticleIDs),
                                MaxDownloadSize = update.MaxDownloadSize,
                                RebootRequired = RequiresReboot(update),
                                UpdateID = GetUpdateId(update)
                            });
                        }
                    }
                    finally
                    {
                        ReleaseComObject(update);
                    }
                }

                Console.WriteLine($"Found {pendingCount} pending update(s)");
            }
            catch (COMException ex)
            {
                HandleSearchError(ex, "pending updates");
            }
            finally
            {
                ReleaseComObject(updateCollection);
                ReleaseComObject(searchResult);
            }

            return updates;
        }

        /// <summary>
        /// Gets applicable updates that are not yet installed (includes both downloaded and not downloaded)
        /// </summary>
        public List<UpdateInfo> GetApplicableUpdates(bool includeOptional = false)
        {
            var updates = new List<UpdateInfo>();
            ISearchResult searchResult = null;
            IUpdateCollection updateCollection = null;

            try
            {
                Console.WriteLine("Searching for applicable updates...");

                // Search for all non-installed updates
                string searchCriteria = includeOptional 
                    ? "IsInstalled=0" 
                    : "IsInstalled=0 and Type='Software'";

                searchResult = _updateSearcher.Search(searchCriteria);
                updateCollection = searchResult.Updates;

                Console.WriteLine($"Found {updateCollection.Count} applicable update(s)");

                foreach (IUpdate update in updateCollection)
                {
                    try
                    {
                        updates.Add(new UpdateInfo
                        {
                            Title = update.Title,
                            Description = update.Description,
                            IsDownloaded = update.IsDownloaded,
                            IsMandatory = update.IsMandatory,
                            KBArticleIDs = GetKBArticles(update.KBArticleIDs),
                            MaxDownloadSize = update.MaxDownloadSize,
                            MinDownloadSize = update.MinDownloadSize,
                            RebootRequired = RequiresReboot(update),
                            SeverityLevel = update.MsrcSeverity,
                            UpdateID = GetUpdateId(update),
                            SupportUrl = update.SupportUrl,
                            Categories = GetCategories(update.Categories)
                        });
                    }
                    finally
                    {
                        ReleaseComObject(update);
                    }
                }
            }
            catch (COMException ex)
            {
                HandleSearchError(ex, "applicable updates");
            }
            finally
            {
                ReleaseComObject(updateCollection);
                ReleaseComObject(searchResult);
            }

            return updates;
        }

        /// <summary>
        /// Gets installed updates history
        /// </summary>
        public List<UpdateHistoryInfo> GetUpdateHistory(int count = 20)
        {
            var history = new List<UpdateHistoryInfo>();
            IUpdateSearcher searcher = null;
            IUpdateHistoryEntryCollection historyCollection = null;

            try
            {
                Console.WriteLine($"Retrieving update history (last {count} entries)...");

                searcher = _updateSession.CreateUpdateSearcher();
                int totalHistory = searcher.GetTotalHistoryCount();
                int actualCount = Math.Min(count, totalHistory);

                historyCollection = searcher.QueryHistory(0, actualCount);

                foreach (IUpdateHistoryEntry entry in historyCollection)
                {
                    try
                    {
                        history.Add(new UpdateHistoryInfo
                        {
                            Title = entry.Title,
                            Date = entry.Date,
                            Operation = GetOperationText(entry.Operation),
                            ResultCode = GetResultText(entry.ResultCode),
                            Description = entry.Description,
                            UpdateID = GetUpdateId(entry)
                        });
                    }
                    finally
                    {
                        ReleaseComObject(entry);
                    }
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error retrieving update history: {ex.Message}");
            }
            finally
            {
                ReleaseComObject(historyCollection);
                ReleaseComObject(searcher);
            }

            return history;
        }

        /// <summary>
        /// Gets installed Defender/antivirus definition updates history
        /// </summary>
        public List<UpdateHistoryInfo> GetDefenderUpdateHistory(int count = 20)
        {
            var history = new List<UpdateHistoryInfo>();
            IUpdateSearcher searcher = null;
            IUpdateHistoryEntryCollection historyCollection = null;

            try
            {
                Console.WriteLine($"Retrieving Defender update history (last {count} entries)...");

                searcher = _updateSession.CreateUpdateSearcher();
                int totalHistory = searcher.GetTotalHistoryCount();

                // We may need to look through more entries to find enough Defender updates
                int actualCount = Math.Min(count * 10, totalHistory); // Search through more entries
                historyCollection = searcher.QueryHistory(0, actualCount);

                foreach (IUpdateHistoryEntry entry in historyCollection)
                {
                    try
                    {
                        // Check if this is a Defender/Definition update
                        string title = entry.Title ?? "";
                        if (IsDefenderUpdate(title))
                        {
                            history.Add(new UpdateHistoryInfo
                            {
                                Title = entry.Title,
                                Date = entry.Date,
                                Operation = GetOperationText(entry.Operation),
                                ResultCode = GetResultText(entry.ResultCode),
                                Description = entry.Description,
                                UpdateID = GetUpdateId(entry),
                                IsDefenderUpdate = true
                            });

                            // Stop when we have enough Defender updates
                            if (history.Count >= count)
                                break;
                        }
                    }
                    finally
                    {
                        ReleaseComObject(entry);
                    }
                }

                Console.WriteLine($"Found {history.Count} Defender update entries");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error retrieving Defender update history: {ex.Message}");
            }
            finally
            {
                ReleaseComObject(historyCollection);
                ReleaseComObject(searcher);
            }

            return history;
        }

        /// <summary>
        /// Gets non-Defender update history (excludes definition updates)
        /// </summary>
        public List<UpdateHistoryInfo> GetNonDefenderUpdateHistory(int count = 20)
        {
            var history = new List<UpdateHistoryInfo>();
            IUpdateSearcher searcher = null;
            IUpdateHistoryEntryCollection historyCollection = null;

            try
            {
                Console.WriteLine($"Retrieving update history (excluding Defender, last {count} entries)...");

                searcher = _updateSession.CreateUpdateSearcher();
                int totalHistory = searcher.GetTotalHistoryCount();

                // Search through more entries to find enough non-Defender updates
                // Use a larger multiplier since Defender updates are frequent
                int actualCount = Math.Min(count * 20, totalHistory);
                historyCollection = searcher.QueryHistory(0, actualCount);

                foreach (IUpdateHistoryEntry entry in historyCollection)
                {
                    try
                    {
                        string title = entry.Title ?? "";

                        // Only include non-Defender updates
                        if (!IsDefenderUpdate(title))
                        {
                            history.Add(new UpdateHistoryInfo
                            {
                                Title = entry.Title,
                                Date = entry.Date,
                                Operation = GetOperationText(entry.Operation),
                                ResultCode = GetResultText(entry.ResultCode),
                                Description = entry.Description,
                                UpdateID = GetUpdateId(entry),
                                IsDefenderUpdate = false
                            });

                            if (history.Count >= count)
                                break;
                        }
                    }
                    finally
                    {
                        ReleaseComObject(entry);
                    }
                }

                Console.WriteLine($"Found {history.Count} non-Defender update entries");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error retrieving update history: {ex.Message}");
            }
            finally
            {
                ReleaseComObject(historyCollection);
                ReleaseComObject(searcher);
            }

            return history;
        }

        /// <summary>
        /// Determines if an update is a Defender/antivirus definition update
        /// </summary>
        private bool IsDefenderUpdate(string title)
        {
            if (string.IsNullOrEmpty(title))
                return false;

            string lowerTitle = title.ToLower();

            // Check for common Defender/definition update patterns
            return lowerTitle.Contains("definition update") ||
                   lowerTitle.Contains("windows defender") ||
                   lowerTitle.Contains("microsoft defender") ||
                   lowerTitle.Contains("antivirus") ||
                   lowerTitle.Contains("anti-virus") ||
                   lowerTitle.Contains("security intelligence") ||
                   lowerTitle.Contains("virus and spyware definitions") ||
                   lowerTitle.Contains("windows malicious software removal");
        }

        private string GetOperationText(WUApiLib.tagUpdateOperation operation)
        {
            switch (operation)
            {
                case WUApiLib.tagUpdateOperation.uoInstallation: return "Installation";
                case WUApiLib.tagUpdateOperation.uoUninstallation: return "Uninstallation";
                default: return operation.ToString();
            }
        }

        private string GetResultText(WUApiLib.OperationResultCode resultCode)
        {
            switch (resultCode)
            {
                case WUApiLib.OperationResultCode.orcNotStarted: return "Not Started";
                case WUApiLib.OperationResultCode.orcInProgress: return "In Progress";
                case WUApiLib.OperationResultCode.orcSucceeded: return "Succeeded";
                case WUApiLib.OperationResultCode.orcSucceededWithErrors: return "Succeeded with Errors";
                case WUApiLib.OperationResultCode.orcFailed: return "Failed";
                case WUApiLib.OperationResultCode.orcAborted: return "Aborted";
                default: return resultCode.ToString();
            }
        }

        private List<string> GetKBArticles(IStringCollection kbCollection)
        {
            var articles = new List<string>();
            try
            {
                if (kbCollection != null)
                {
                    foreach (string kb in kbCollection)
                    {
                        articles.Add(kb);
                    }
                }
                return articles;
            }
            finally
            {
                ReleaseComObject(kbCollection);
            }
        }

        private List<string> GetCategories(ICategoryCollection categories)
        {
            var categoryList = new List<string>();
            try
            {
                if (categories != null)
                {
                    foreach (ICategory category in categories)
                    {
                        try
                        {
                            categoryList.Add(category.Name);
                        }
                        finally
                        {
                            ReleaseComObject(category);
                        }
                    }
                }
                return categoryList;
            }
            finally
            {
                ReleaseComObject(categories);
            }
        }

        private static string GetUpdateId(IUpdate update)
        {
            var identity = update.Identity;
            try
            {
                return identity?.UpdateID;
            }
            finally
            {
                ReleaseComObject(identity);
            }
        }

        private static string GetUpdateId(IUpdateHistoryEntry entry)
        {
            var identity = entry.UpdateIdentity;
            try
            {
                return identity?.UpdateID;
            }
            finally
            {
                ReleaseComObject(identity);
            }
        }

        private static bool RequiresReboot(IUpdate update)
        {
            var behavior = update.InstallationBehavior;
            try
            {
                return behavior != null &&
                    behavior.RebootBehavior != WUApiLib.InstallationRebootBehavior.irbNeverReboots;
            }
            finally
            {
                ReleaseComObject(behavior);
            }
        }

        private void HandleSearchError(COMException ex, string operationType)
        {
            const int WU_E_INVALID_CRITERIA = unchecked((int)0x80240032);
            const int WU_E_PT_INVALID_URL = unchecked((int)0x80240002);
            const int WU_E_NO_SERVICE = unchecked((int)0x80240437);

            Console.ForegroundColor = ConsoleColor.Red;

            if (ex.ErrorCode == WU_E_INVALID_CRITERIA)
            {
                Console.WriteLine($"Error searching for {operationType}: Invalid search criteria (0x80240032)");
                Console.WriteLine("This can occur when:");
                Console.WriteLine("  - Windows Update service is not properly initialized");
                Console.WriteLine("  - Windows Update database is corrupted");
                Console.WriteLine("  - System requires a restart");
                Console.WriteLine("\nTry running: WinUdateDiag --diagnose");
            }
            else if (ex.ErrorCode == WU_E_PT_INVALID_URL)
            {
                Console.WriteLine($"Error searching for {operationType}: Invalid update server URL (0x80240002)");
                Console.WriteLine("Check your WSUS/Windows Update configuration.");
            }
            else if (ex.ErrorCode == WU_E_NO_SERVICE)
            {
                Console.WriteLine($"Error searching for {operationType}: Windows Update service is not available (0x80240437)");
                Console.WriteLine("Ensure the Windows Update service is running.");
            }
            else
            {
                Console.WriteLine($"Error searching for {operationType}: {ex.Message} (0x{ex.ErrorCode:X})");
            }

            Console.ResetColor();
        }

        /// <summary>
        /// Checks if drivers are excluded by MDM policy
        /// </summary>
        private bool CheckIfDriversExcludedByMDM()
        {
            try
            {
                // Check PolicyManager for ExcludeWUDriversInQualityUpdate
                using (RegistryKey baseKey = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64))
                using (RegistryKey key = baseKey.OpenSubKey(@"SOFTWARE\Microsoft\PolicyManager\current\device\Update"))
                {
                    if (key != null)
                    {
                        object value = key.GetValue("ExcludeWUDriversInQualityUpdate");
                        if (value != null && value.ToString() == "1")
                        {
                            return true;
                        }
                    }
                }
            }
            catch
            {
                // If we can't read the registry, assume drivers aren't excluded
            }

            return false;
        }

        /// <summary>
        /// Gets driver updates that are blocked by MDM policy
        /// This attempts to search for drivers even when ExcludeWUDriversInQualityUpdate is enabled
        /// </summary>
        public List<UpdateInfo> GetBlockedDrivers()
        {
            var updates = new List<UpdateInfo>();
            ISearchResult searchResult = null;
            IUpdateCollection updateCollection = null;

            // First check if drivers are actually excluded
            if (!CheckIfDriversExcludedByMDM())
            {
                Console.WriteLine("Driver updates are not excluded by MDM policy.");
                return updates;
            }

            try
            {
                Console.WriteLine("Searching for driver updates that are blocked by MDM policy...");
                Console.WriteLine("(Attempting to enumerate drivers despite ExcludeWUDriversInQualityUpdate policy)");

                // Search specifically for driver updates
                // Type='Driver' will attempt to find driver updates
                string searchCriteria = "IsInstalled=0 and Type='Driver'";

                searchResult = _updateSearcher.Search(searchCriteria);
                updateCollection = searchResult.Updates;

                Console.WriteLine($"Found {updateCollection.Count} driver update(s) blocked by policy");

                foreach (IUpdate update in updateCollection)
                {
                    try
                    {
                        updates.Add(new UpdateInfo
                        {
                            Title = update.Title,
                            Description = update.Description,
                            IsDownloaded = update.IsDownloaded,
                            IsMandatory = update.IsMandatory,
                            KBArticleIDs = GetKBArticles(update.KBArticleIDs),
                            MaxDownloadSize = update.MaxDownloadSize,
                            MinDownloadSize = update.MinDownloadSize,
                            RebootRequired = RequiresReboot(update),
                            SeverityLevel = update.MsrcSeverity,
                            UpdateID = GetUpdateId(update),
                            SupportUrl = update.SupportUrl,
                            Categories = GetCategories(update.Categories)
                        });
                    }
                    finally
                    {
                        ReleaseComObject(update);
                    }
                }
            }
            catch (COMException ex)
            {
                Console.ForegroundColor = ConsoleColor.Red;
                Console.WriteLine($"\n✗ Error searching for driver updates:");
                Console.WriteLine($"  Error Code: 0x{ex.ErrorCode:X8}");

                // Note: Type='Driver' search may not work if the policy is enforced at API level
                if ((uint)ex.ErrorCode == 0x80240032 || (uint)ex.ErrorCode == 0x80240002)
                {
                    Console.WriteLine("\n  The MDM policy appears to be enforced at the Windows Update API level,");
                    Console.WriteLine("  preventing driver enumeration even with direct Type='Driver' queries.");
                    Console.WriteLine("  This is expected behavior when ExcludeWUDriversInQualityUpdate is enabled.");
                    Console.WriteLine("\n  To see blocked drivers, you would need to:");
                    Console.WriteLine("  1. Temporarily disable the MDM policy");
                    Console.WriteLine("  2. Contact your IT administrator");
                    Console.WriteLine("  3. Check Device Manager for devices with available driver updates");
                }
                else
                {
                    Console.WriteLine($"  {ex.Message}");
                }
                Console.ResetColor();
            }
            finally
            {
                ReleaseComObject(updateCollection);
                ReleaseComObject(searchResult);
            }

            return updates;
        }

        /// <summary>
        /// Categorizes an update history entry based on its title and description
        /// </summary>
        private static void ReleaseComObject(object comObject)
        {
            if (comObject != null && Marshal.IsComObject(comObject))
            {
                Marshal.FinalReleaseComObject(comObject);
            }
        }

        public void Dispose()
        {
            Dispose(true);
            GC.SuppressFinalize(this);
        }

        protected virtual void Dispose(bool disposing)
        {
            if (_disposed)
                return;

            ReleaseComObject(_updateSearcher);
            ReleaseComObject(_updateSession);
            _disposed = true;
        }

        ~WindowsUpdateManager()
        {
            Dispose(false);
        }

        public static UpdateCategory CategorizeUpdate(string title, string description = "")
        {
            if (string.IsNullOrEmpty(title))
                return UpdateCategory.Other;

            string lowerTitle = title.ToLower();
            string lowerDesc = (description ?? "").ToLower();

            // Definition Updates: MUST be checked FIRST since they can overlap with other categories
            // Defender, antivirus, or definition-related keywords
            if (lowerTitle.Contains("definition") || lowerTitle.Contains("defender") || 
                lowerTitle.Contains("antivirus") || lowerTitle.Contains("anti-virus") ||
                lowerTitle.Contains("malware") || lowerTitle.Contains("security intelligence") ||
                lowerTitle.Contains("microsoft defender") || lowerTitle.Contains("windows defender") ||
                lowerTitle.Contains("definition update"))
            {
                return UpdateCategory.DefinitionUpdate;
            }

            // Driver Updates: Contains "driver" keyword
            if (lowerTitle.Contains("driver"))
            {
                return UpdateCategory.DriverUpdate;
            }

            // Feature Updates: Version/build numbers like "26H2", "23H2", "22H2" or explicit "Feature"
            if (lowerTitle.Contains("feature") || 
                System.Text.RegularExpressions.Regex.IsMatch(title, @"\d+H\d+") ||
                System.Text.RegularExpressions.Regex.IsMatch(title, @"version\s+\d+\.\d+") ||
                lowerTitle.Contains("major update") || lowerTitle.Contains("version update") ||
                lowerTitle.Contains("feature update"))
            {
                return UpdateCategory.FeatureUpdate;
            }

            // Quality Updates: KB articles or typical patch keywords
            if (System.Text.RegularExpressions.Regex.IsMatch(title, @"KB\d+") ||
                lowerTitle.Contains("cumulative") || lowerTitle.Contains("security") ||
                lowerTitle.Contains("quality") || lowerTitle.Contains("patch") ||
                lowerTitle.Contains("bugfix"))
            {
                return UpdateCategory.QualityUpdate;
            }

            // Default to Other
            return UpdateCategory.Other;
        }
    }

    public class UpdateInfo
    {
        public string Title { get; set; }
        public string Description { get; set; }
        public bool IsDownloaded { get; set; }
        public bool IsMandatory { get; set; }
        public List<string> KBArticleIDs { get; set; }
        public decimal MaxDownloadSize { get; set; }
        public decimal MinDownloadSize { get; set; }
        public bool RebootRequired { get; set; }
        public string SeverityLevel { get; set; }
        public string UpdateID { get; set; }
        public string SupportUrl { get; set; }
        public List<string> Categories { get; set; }

        public override string ToString()
        {
            string kb = KBArticleIDs != null && KBArticleIDs.Count > 0 
                ? $"KB{string.Join(", KB", KBArticleIDs)}" 
                : "N/A";
            
            double sizeMB = (double)MaxDownloadSize / (1024 * 1024);
            string size = sizeMB > 0 ? $"{sizeMB:F2} MB" : "N/A";
            
            return $"  Title: {Title}\n" +
                   $"  KB: {kb}\n" +
                   $"  Downloaded: {IsDownloaded}\n" +
                   $"  Mandatory: {IsMandatory}\n" +
                   $"  Size: {size}\n" +
                   $"  Reboot Required: {RebootRequired}\n" +
                   $"  Severity: {SeverityLevel ?? "N/A"}\n" +
                   $"  Categories: {(Categories != null && Categories.Count > 0 ? string.Join(", ", Categories) : "N/A")}";
        }
    }

    public class UpdateHistoryInfo
    {
        public string Title { get; set; }
        public DateTime Date { get; set; }
        public string Operation { get; set; }
        public string ResultCode { get; set; }
        public string Description { get; set; }
        public string UpdateID { get; set; }
        public bool IsDefenderUpdate { get; set; }

        public override string ToString()
        {
            return $"  [{Date:yyyy-MM-dd HH:mm:ss}] {Operation} - {ResultCode}\n" +
                   $"  {Title}";
        }
    }
}
