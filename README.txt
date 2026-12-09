DTSIMS2 - Darwin Trading Sales and Inventory System (Windows desktop app)

Database version this app needs: 11
App version: 1.0.0.x (ClickOnce, see "Publishing" below)
What changed and why: CHANGES.md


WHAT YOU NEED
- Windows with .NET Framework 4.8
- Visual Studio 2022 (17.13 or newer) or Visual Studio 2026, with the
  ".NET desktop development" workload. The solution file is DTSIMSs2.slnx.
- MySQL Server 8 on the main laptop (the one that holds the database),
  plus MySQL Workbench for setting it up
- NuGet package MySql.Data 9.7.0. It is listed in DTSIMS2.vbproj and Visual
  Studio restores it by itself on the first build.


BUILD AND RUN
1. Get the code: clone this repository (or copy the folder) to e.g. C:\DTSIMS2\
2. Open C:\DTSIMS2\DTSIMSs2.slnx (or DTSIMS2.vbproj) in Visual Studio.
3. Build > Rebuild Solution. If MySql.Data is missing, right-click the solution
   > Restore NuGet Packages, then rebuild.
4. Press F5.


SET UP THE DATABASE (main laptop, once)
1. In MySQL Workbench create the database dtsims2_db and a MySQL account the app
   can log in with (the app's default account name is darwin_server). Give it
   all rights on dtsims2_db, including ALTER, CREATE and DROP: the app updates
   the database by itself (see below).
2. Import dtsims2_db.sql into dtsims2_db.
   This full database copy is NOT in GitHub (it holds private records, see
   .gitignore). Keep it in the shop's private project folder.
   It is an older copy (database version 5). That is fine.
3. Start the app. It brings the database from version 5 up to 11 by itself
   (SchemaUpgrade.vb) and then applies the small rule changes that have no
   version number (SchemaUpgrade.EnsureCurrentRules).

If the app says it could not update the database (usually the MySQL account
has no ALTER / DROP right), make a backup first, then run the scripts in the
Database folder by hand in MySQL Workbench, in order, from the one after your
current version:
   06_sms_queue.sql                     version 6   text message queue
   07_permissions_and_reset.sql         version 7   per-user permissions, "before reset" backups
   08_sessions_and_payments.sql         version 8   one computer per account, payment methods
   09_reference_rules.sql               version 9   reference number rule per payment method
   10_supplier_company_address.sql      (rule)      suppliers unique by company + address
   11_remove_unused_tables.sql          (rule)      drops loss_records, product_images,
                                                    mobile_sync_requests, mobile_devices
   12_per_kilo_and_supplier_returns.sql version 11  products sold per kilo, supplier returns
Each script says at the top what it does and whether it is safe to run twice.
Check the result with:  SELECT MAX(version) FROM schema_version;   (should say 11)

A copy of the app that is OLDER than the database refuses to start and says
"Install the latest version of the app". Update every laptop when you update one.


WHAT HAPPENS WHEN IT STARTS
 a. Connects to dtsims2_db. If it can't, the "Database connection" screen asks
    for the server, port, database, user and password.
 b. Checks the database version and updates it if needed (see above).
 c. No Superadmin yet?   -> "Create the Superadmin" screen
 d. Login screen         -> main window (Home: Menu or Dashboard)
 Log out (Account menu)  -> back to the login screen

One account can be logged in on one computer and one phone at the same time.
Logging in on a second computer asks first, then logs the first one off.


OTHER LAPTOPS
Install the same app version, then on the "Database connection" screen enter
the main laptop's network address instead of localhost. The main laptop's
firewall must allow MySQL (port 3306) and the MySQL account must be allowed to
connect from the other laptops.


WHERE SETTINGS ARE SAVED (per Windows user, on each computer)
%APPDATA%\DTSIMS2\
  connection.cfg   database connection. The password is encrypted (Windows DPAPI).
                   Defaults: localhost : 3306, dtsims2_db, darwin_server
  devices.cfg      this computer's own settings: receipt printer, text size,
                   Home Menu / Dashboard choice
  perf.log         only when an empty file perf.enable is created here
                   (optional timing log)
Shop-wide settings (VAT, stock thresholds, permissions, payment methods,
discounts, backup folder) are saved in the database.


AFTER THE FIRST LOGIN (Superadmin)
- Settings > Database Settings: choose the backup folder, make a first backup.
  Backup, restore, delete and reset ask for the Superadmin password and a typed
  word. Backups end with a checksum; a changed or damaged file is refused.
- Settings > Permission Maintenance: what Admins and Cashiers may open, per role
  or per person.
- File Maintenance > Payment Methods: add GCash, Maya, banks ... with their QR
  code and reference number rule (Cash is always there).
- Utilities > Devices: check and test the SMS modem, receipt printer and
  barcode scanner.
- Settings > Text Size: Default, Medium or Large, per computer, after a restart.


PUBLISHING (installing on the shop laptops)
Build > Publish DTSIMS2 (ClickOnce). The publish folder is C:\DTSIMS APP\ and
the app installs from disk; it does not update itself. Run setup.exe from the
new publish on every laptop. The version number goes up by one on each publish.
