Installation
============

You need

- the .NET SDK 8 or newer. The generated code needs .NET 8 and C# 12, or newer;
- Java 8 or newer, only to build: in the folder that the environment variable ``JAVA_HOME`` names, or ``java`` on the
  ``PATH``;
- a CookCC jar with the XML Table Exchange format (:cookcc:`output/xtx`). It is on CookCC's master branch, but not in a
  release yet, so `build it from source <https://github.com/coconut2015/cookcc>`__.

The package is not on nuget.org yet. Build it in a clone of `cookcc-cs <https://github.com/coconut2015/cookcc-cs>`__:

.. code-block:: console

   dotnet pack src/CookCC.Package -o local/packages

Then, in your own project:

1. Name that folder in a ``nuget.config``, next to the project or above it:

   .. code-block:: xml

      <configuration>
        <packageSources>
          <add key="cookcc-cs" value="path/to/cookcc-cs/local/packages" />
        </packageSources>
      </configuration>

2. Add the package to the project. ``PrivateAssets`` keeps it away from the users of a library that you make:

   .. code-block:: xml

      <PackageReference Include="CookCC" Version="0.1.0-dev" PrivateAssets="all" />

3. Say where the CookCC jar is, with the environment variable ``COOKCC_JAR`` or in the project:

   .. code-block:: xml

      <CookCCJar>path/to/cookcc.jar</CookCCJar>

A project without a grammar needs neither Java nor the jar. One with a grammar can also be built without them, from
generated code that is checked in: see :ref:`build-check-in`.

If the build fails with COOKCC901 to COOKCC906, :ref:`messages-tool` says what to do.
