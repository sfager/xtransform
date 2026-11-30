<?xml version="1.0"?>
<xsl:stylesheet version="1.0" xmlns:xsl="http://www.w3.org/1999/XSL/Transform" xmlns:axsl="urn:alias" xmlns:skip="urn:skip" xmlns:keep="urn:keep" exclude-result-prefixes="skip">
<xsl:namespace-alias stylesheet-prefix="axsl" result-prefix="xsl"/>
<xsl:output method="xml" omit-xml-declaration="yes"/>
<xsl:template match="/"><axsl:stylesheet version="1.0"><axsl:template match="/"><keep:out skip:a="1"><skip:inner/></keep:out></axsl:template></axsl:stylesheet></xsl:template>
</xsl:stylesheet>
