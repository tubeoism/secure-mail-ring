# The two add-ins this repository builds. Dot-sourced by the install and uninstall scripts.
$SmrCatalog = @{
    Spike = @{
        ProgId       = 'SecureMailRing.Spike'
        Clsid        = '{FD7C6305-F794-4395-8237-5141B555B0A5}'
        Class        = 'SecureMailRing.Spike.SpikeConnect'
        Dll          = 'SecureMailRing.Spike.dll'
        FriendlyName = 'Secure Mail Ring (spike)'
        Description  = 'Spike G2: kiem tra nap add-in theo user, ItemSend, doc nguoi nhan.'
    }
    AddIn = @{
        ProgId       = 'SecureMailRing.AddIn'
        Clsid        = '{FD2298D9-8D5B-483A-92AB-C05E92538ECC}'
        Class        = 'SecureMailRing.AddIn.Connect'
        Dll          = 'SecureMailRing.AddIn.dll'
        FriendlyName = 'Secure Mail Ring'
        Description  = 'Kiem tra nguoi nhan, ten tep dinh kem va domain gan giong truoc khi gui.'
    }
}

# HKCU\Software\Classes is seen through separate 32-bit and 64-bit views; Office of either
# bitness must find the class, so every key is written to both views.
$SmrViews = @([Microsoft.Win32.RegistryView]::Registry64, [Microsoft.Win32.RegistryView]::Registry32)

function Open-SmrUserRoot([Microsoft.Win32.RegistryView] $View) {
    [Microsoft.Win32.RegistryKey]::OpenBaseKey([Microsoft.Win32.RegistryHive]::CurrentUser, $View)
}
