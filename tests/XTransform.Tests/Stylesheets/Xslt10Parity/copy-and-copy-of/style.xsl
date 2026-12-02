<?xml version="1.0"?>
<xsl:stylesheet version="1.0" xmlns:xsl="http://www.w3.org/1999/XSL/Transform">
<xsl:output method="xml" omit-xml-declaration="yes"/>
<xsl:template match="/"><r><xsl:copy-of select="library/book[2]/@*"/><xsl:for-each select="library/book[1]"><xsl:copy><xsl:copy-of select="@year"/><xsl:attribute name="added">y</xsl:attribute><xsl:copy-of select="title"/></xsl:copy></xsl:for-each><xsl:copy-of select="library/book[3]/tags"/><xsl:copy-of select="library/book[4]/tags/tag[1]"/></r></xsl:template>
</xsl:stylesheet>
