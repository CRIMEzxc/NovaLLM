// NovaLLM Android: a remote for NovaLLM running on your computer. The interface is the same web page, built into the app.
plugins {
    id("com.android.application")
}

val novaVersion = (project.findProperty("novaVersion") as String?) ?: "3.2.1"
val parts = novaVersion.split(".").map { it.toIntOrNull() ?: 0 } + listOf(0, 0, 0)

android {
    namespace = "com.novalabs.novallm"
    compileSdk = 35

    defaultConfig {
        applicationId = "com.novalabs.novallm"
        minSdk = 24
        targetSdk = 35
        versionCode = parts[0] * 10000 + parts[1] * 100 + parts[2]
        versionName = novaVersion
        // the on-phone AI is built for 64-bit ARM, which nearly every phone from the last years has
        ndk { abiFilters += listOf("arm64-v8a") }
        externalNativeBuild { cmake { arguments += listOf("-DCMAKE_BUILD_TYPE=Release") } }
    }

    externalNativeBuild {
        cmake { path = file("src/main/cpp/CMakeLists.txt") }
    }

    // If the signing key (ANDROID_KEYSTORE) is set on GitHub, it signs with it, so updates install over the old version.
    val ks = file("../release.jks")
    signingConfigs {
        if (ks.exists()) create("release") {
            storeFile = ks
            // the keystore itself is the secret (ANDROID_KEYSTORE); its password may be set too
            val pw = System.getenv("ANDROID_KEY_PASSWORD").takeUnless { it.isNullOrEmpty() } ?: "novallm-release"
            storePassword = pw
            keyAlias = "novallm"
            keyPassword = pw
        }
    }

    buildTypes {
        release {
            isMinifyEnabled = false
            signingConfig = if (ks.exists()) signingConfigs.getByName("release") else signingConfigs.getByName("debug")
        }
    }

    compileOptions {
        sourceCompatibility = JavaVersion.VERSION_17
        targetCompatibility = JavaVersion.VERSION_17
    }
}

dependencies {
    implementation("androidx.webkit:webkit:1.12.1")
    implementation("androidx.core:core:1.13.1")
}
