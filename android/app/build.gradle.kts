import java.util.Properties

plugins { id("com.android.application") }

val signingFile = rootProject.file(".signing/release.properties")
val signing = Properties().apply { if (signingFile.isFile) signingFile.inputStream().use { load(it) } }

android {
    namespace = "com.tritime.app"
    compileSdk { version = release(37) { minorApiLevel = 0 } }
    buildToolsVersion = "36.0.0"
    defaultConfig {
        applicationId = "com.tritime.app"
        minSdk = 26
        targetSdk = 36
        versionCode = 8
        versionName = "3.2.0-rc.2"
        testInstrumentationRunner = providers.gradleProperty("workspaceTestRunner").getOrElse("com.tritime.app.WidgetInstrumentation")
    }
    sourceSets.getByName("main").assets.srcDir(rootProject.file("../shared/clock-data"))
    signingConfigs {
        if (signingFile.isFile) create("release") {
            storeFile = rootProject.file(".signing/release.jks")
            storePassword = signing.getProperty("storePassword")
            keyAlias = signing.getProperty("keyAlias")
            keyPassword = signing.getProperty("keyPassword")
        }
    }
    buildTypes {
        release {
            isMinifyEnabled = false
            if (signingFile.isFile) signingConfig = signingConfigs.getByName("release")
        }
    }
    compileOptions {
        sourceCompatibility = JavaVersion.VERSION_17
        targetCompatibility = JavaVersion.VERSION_17
    }
    lint { abortOnError = true; checkReleaseBuilds = true }
}
