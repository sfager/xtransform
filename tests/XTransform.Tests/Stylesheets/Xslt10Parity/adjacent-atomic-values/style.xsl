<?xml version="1.0"?>
<xsl:stylesheet version="1.0" xmlns:xsl="http://www.w3.org/1999/XSL/Transform">
<xsl:output method="xml" omit-xml-declaration="yes"/>
<xsl:template match="/"><r><xsl:copy-of select="'text'"/><xsl:copy-of select="1 + 1"/><xsl:value-of select="'a'"/><xsl:value-of select="'b'"/></r></xsl:template>
</xsl:stylesheet>
